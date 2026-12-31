using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Loynks.Specifications.Worktrees;

/// <summary>
/// Blocks whoever opens a file, until it is disposed. That stops a scan of the folder at a known place, however fast it is.<br/>
/// It is what Windows calls a batch opportunistic lock.
/// </summary>
[SupportedOSPlatform("windows")]
sealed class FileOpenBarrier : IDisposable
{
   readonly SafeFileHandle _file;
   readonly ManualResetEvent _reached = new(false);
   readonly nint _request = Marshal.AllocHGlobal(Marshal.SizeOf<NativeOverlapped>());

   public FileOpenBarrier(string path)
   {
      _file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.Asynchronous);
      // The lowest bit tells Windows not to queue the completion to the thread pool of .NET, which didn't make the request.
      var reached = _reached.SafeWaitHandle.DangerousGetHandle() | 1;
      Marshal.StructureToPtr(new NativeOverlapped { EventHandle = reached }, _request, fDeleteOld: false);

      var error = 0;
      // Windows refuses while another program has the file open, as a virus scanner can have a new one.
      if (!SpinWait.SpinUntil(TryRequest, TimeSpan.FromSeconds(10))) throw new Win32Exception(error);

      bool TryRequest()
      {
         const int requestBatchOplock = 0x00090008;
         const int ioPending = 997;
         error = DeviceIoControl(_file, requestBatchOplock, 0, 0, 0, 0, 0, _request) ? 0 : Marshal.GetLastPInvokeError();
         return error == ioPending;
      }
   }

   /// <summary>Completes once something waits to open the file.</summary>
   public async Task ReachedAsync()
   {
      if (!await Task.Run(() => _reached.WaitOne(TimeSpan.FromSeconds(10)))) throw new TimeoutException("Nothing opened the file.");
   }

   public void Dispose()
   {
      _file.Dispose();
      _reached.WaitOne(); // Closing the file ends a request that nothing has reached. Until then, Windows can write to it.
      _reached.Dispose();
      Marshal.FreeHGlobal(_request);
   }

   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   [DllImport("kernel32.dll", SetLastError = true)]
   static extern bool DeviceIoControl(SafeFileHandle file, int code, nint input, int inputSize, nint output, int outputSize,
                                      nint returned, nint overlapped);
}
