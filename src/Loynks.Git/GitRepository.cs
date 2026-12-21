using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]

namespace Loynks.Git;

//todo: Replace this wrapper, GitReadException and Build-Git.ps1 with a LibGit2Sharp that opens relative worktrees
//   without setup and reads a linked worktree's own configuration. The official LibGit2Sharp 0.32.0 does neither, and
//   Octopus.LibGit2Sharp 0.32.0-octopus.2 only the first. Loynks and Cloyt must switch to the same package, since Cloyt
//   runs Loynks in its own process and can load only one LibGit2Sharp.dll. Magnus deferred the switch on 2026-12-21:
//   [I figure cloyt should switch.](cloyt:topic?id=99caa8ebcf12485794886765ad373135)

/// <summary>
/// Owns a read-only libgit2 repository and its index. The versioned DLL recognises
/// relative worktrees itself, independently of any Git library loaded by the application.
/// </summary>
sealed partial class GitRepository : SafeHandle
{
   const string Library = "loynks-git2-1-9-8";
   const int NotFound = -3; // GIT_ENOTFOUND
   readonly bool _initialized;
   nint _index;

   internal GitRepository() : base(0, ownsHandle: true)
   {
      // libgit2 counts its users. Even a search that finds nothing must balance this call.
      Check(Initialize());
      _initialized = true;
   }

   public override bool IsInvalid => !_initialized;

   /// <summary>Returns the enclosing working directory, or null outside a working tree.</summary>
   public string? OpenWorkingDirectory(string directory)
   {
      var result = Open(out handle, directory, 0, 0);
      if (result == NotFound) return null;
      Check(result);
      var path = Workdir(this);
      if (path == 0) return null; // A bare repository has no working files.
      Check(OpenIndex(out _index, this));
      return Marshal.PtrToStringUTF8(path);
   }

   public bool Ignores(string path)
   {
      Check(IsIgnored(out var ignored, this, path));
      return ignored != 0;
   }

   public bool Tracks(string path)
   {
      var result = FindEntry(0, _index, path);
      GC.KeepAlive(this);
      if (result == NotFound) return false;
      Check(result);
      return true;
   }

   public IEnumerable<string> TrackedPaths()
   {
      var count = EntryCount(_index);
      for (nuint i = 0; i < count; i++) yield return PathAt(i);
   }

   unsafe string PathAt(nuint position)
   {
      var path = Marshal.PtrToStringUTF8(Entry(_index, position)->Path);
      GC.KeepAlive(this);
      return path!;
   }

   // git_index_entry from include/git2/index.h. The private build uses the stable
   // SHA-1 ABI (experimental SHA-256 disabled). The index owns each entry and path.
   [StructLayout(LayoutKind.Sequential)]
   unsafe struct IndexEntry
   {
      public fixed uint CreationTime[2];
      public fixed uint ModificationTime[2];
      public uint Device, Inode, Mode, User, Group, FileSize;
      public fixed byte ObjectId[20];
      public ushort Flags, ExtendedFlags;
      public nint Path;
   }

   protected override bool ReleaseHandle()
   {
      FreeIndex(_index);
      Free(handle);
      return Shutdown() >= 0;
   }

   static void Check(int result)
   {
      if (result >= 0) return;
      var error = LastError();
      // The first field of git_error is the message, valid until the next libgit2 call.
      var message = error == 0 ? null : Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(error));
      throw new GitReadException(message ?? $"libgit2 error {result}");
   }

   // The trusted assembly and the versioned DLL are deployed together. Test runners
   // can load them from outside the application directory. Never search PATH or cwd.
#pragma warning disable CA5393
   [LibraryImport(Library, EntryPoint = "git_libgit2_init")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial int Initialize();

   [LibraryImport(Library, EntryPoint = "git_libgit2_shutdown")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial int Shutdown();

   [LibraryImport(Library, EntryPoint = "git_error_last")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial nint LastError();

   [LibraryImport(Library, EntryPoint = "git_repository_open_ext", StringMarshalling = StringMarshalling.Utf8)]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial int Open(out nint repository, string directory, uint flags, nint ceilingDirectories);

   [LibraryImport(Library, EntryPoint = "git_repository_workdir")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial nint Workdir(GitRepository repository);

   [LibraryImport(Library, EntryPoint = "git_repository_free")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial void Free(nint repository);

   [LibraryImport(Library, EntryPoint = "git_repository_index")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial int OpenIndex(out nint index, GitRepository repository);

   [LibraryImport(Library, EntryPoint = "git_index_free")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial void FreeIndex(nint index);

   [LibraryImport(Library, EntryPoint = "git_index_find", StringMarshalling = StringMarshalling.Utf8)]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial int FindEntry(nint position, nint index, string path);

   [LibraryImport(Library, EntryPoint = "git_index_entrycount")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial nuint EntryCount(nint index);

   [LibraryImport(Library, EntryPoint = "git_index_get_byindex")]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static unsafe partial IndexEntry* Entry(nint index, nuint position);

   [LibraryImport(Library, EntryPoint = "git_ignore_path_is_ignored", StringMarshalling = StringMarshalling.Utf8)]
   [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
   private static partial int IsIgnored(out int ignored, GitRepository repository, string path);
#pragma warning restore CA5393
}
