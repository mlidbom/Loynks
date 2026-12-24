using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Loynks.Indexing.Watching;

/// <summary>
/// Read batches on one sleeping thread per root. Thousands of build notifications otherwise wake
/// the thread pool individually, even when none of the changed files belong to the index.
/// </summary>
[SupportedOSPlatform("windows")]
static partial class WindowsDirectoryChanges
{
   //performance: A burst of changes can overflow this buffer, and the next update then rereads the whole root. That took
   //   5.7 s instead of 0.7 to 1.0 s when a built worktree of Cloyt was deleted (dev_docs/measurements/WorktreeDeletion).
   //   Try a larger buffer for local folders. ReadDirectoryChangesW allows at most 64 KB for folders on a network.
   const int BufferSize = 64 * 1024;
   const int NotifyEnumDir = 1022;
   const int OperationAborted = 995;

   /// <summary>Passes each changed path to <paramref name="changed"/>, or <paramref name="root"/> itself where notifications were lost.</summary>
   public static Task Start(string root, Action<string> changed, TaskCompletionSource ready, CancellationToken stopping) =>
      Task.Factory.StartNew(() => Watch(root, changed, ready, stopping), CancellationToken.None,
                           TaskCreationOptions.LongRunning, TaskScheduler.Default);

   static void Watch(string root, Action<string> changed, TaskCompletionSource ready, CancellationToken stopping)
   {
      // Reopen a root that went away. Reconcile while it is gone, and again once the new handle is listening.
      while (!stopping.IsCancellationRequested)
      {
         var error = Read(root, changed, ready, stopping);
         if (stopping.IsCancellationRequested) return;
         if (!ready.Task.IsCompleted) throw new IOException($"Could not watch {root}", new Win32Exception(error));
         changed(root);
         if (stopping.WaitHandle.WaitOne(TimeSpan.FromSeconds(2))) return;
      }
   }

   static unsafe int Read(string root, Action<string> changed, TaskCompletionSource ready, CancellationToken stopping)
   {
      const int listDirectory = 1;
      const int backupSemantics = 0x02000000;
      using var directory = CreateFileW(root, listDirectory, FileShare.ReadWrite | FileShare.Delete, 0,
                                         FileMode.Open, backupSemantics | (int)FileOptions.Asynchronous, 0);
      if (directory.IsInvalid) return Marshal.GetLastPInvokeError();

      using var completed = new ManualResetEvent(false);
      var filter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size;
      var buffer = GC.AllocateUninitializedArray<byte>(BufferSize, pinned: true);
      var reopening = ready.Task.IsCompleted;
      fixed (byte* bytes = buffer)
      {
         while (!stopping.IsCancellationRequested)
         {
            var operation = new NativeOverlapped { EventHandle = completed.SafeWaitHandle.DangerousGetHandle() };
            if (ReadDirectoryChangesW(directory, bytes, BufferSize, 1, filter, 0, &operation, 0) == 0)
            {
               var error = Marshal.GetLastPInvokeError();
               if (error == NotifyEnumDir) { changed(root); continue; }
               return error;
            }

            // Cancellation may race the first read. Keep both the buffer and the operation
            // alive until Windows confirms completion, even when cancellation won.
            int length;
            int result;
            using (stopping.Register(static state => CancelIoEx((SafeFileHandle)state!, 0), directory))
            {
               try
               {
                  ready.TrySetResult();
                  if (reopening)
                  {
                     changed(root);
                     reopening = false;
                  }
               }
               catch
               {
                  CancelIoEx(directory, 0);
                  throw;
               }
               finally
               {
                  result = GetOverlappedResult(directory, &operation, out length, 1) != 0 ? 0 : Marshal.GetLastPInvokeError();
               }
            }
            if (result != 0 && result != NotifyEnumDir) return result;
            if (result == NotifyEnumDir || length == 0) changed(root);
            else Dispatch(root, buffer.AsSpan(0, length), changed);

            // Windows retains changes between reads on the same handle. Let a burst accumulate.
            Thread.Sleep(1);
         }
      }
      return OperationAborted;
   }

   static void Dispatch(string root, ReadOnlySpan<byte> batch, Action<string> changed)
   {
      const int modified = 3;
      while (true)
      {
         var next = BinaryPrimitives.ReadInt32LittleEndian(batch);
         var action = BinaryPrimitives.ReadInt32LittleEndian(batch[4..]);
         var length = BinaryPrimitives.ReadInt32LittleEndian(batch[8..]);
         var relative = MemoryMarshal.Cast<byte, char>(batch.Slice(12, length));
         if (action != modified || SourceFileWatcher.ContentsMatter(relative)) changed(Path.Join(root, relative));
         if (next == 0) return;
         batch = batch[next..];
      }
   }

   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
   private static partial SafeFileHandle CreateFileW(string path, int access, FileShare share, nint security,
                                                     FileMode creation, int flags, nint template);

   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   [LibraryImport("kernel32.dll", SetLastError = true)]
   private static unsafe partial int ReadDirectoryChangesW(SafeFileHandle handle, byte* buffer, int size, int subtree,
                                                           NotifyFilters filter, nint returned, NativeOverlapped* operation, nint completion);

   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   [LibraryImport("kernel32.dll", SetLastError = true)]
   private static unsafe partial int GetOverlappedResult(SafeFileHandle handle, NativeOverlapped* operation, out int length, int wait);

   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   [LibraryImport("kernel32.dll", SetLastError = true)]
   private static partial int CancelIoEx(SafeFileHandle handle, nint operation);
}
