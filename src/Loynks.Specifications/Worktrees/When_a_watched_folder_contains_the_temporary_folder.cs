using Compze.Must;
using Compze.xUnitBDD;
using Loynks.Indexing;
using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>The user's home folder contains the temporary folder, and can be watched.</summary>
public class When_a_watched_folder_contains_the_temporary_folder : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _shop = new();
   SourceIndex? _index;

   string TemporaryFolder => Path.Combine(_shop.Main, "Temp");
   string CacheFile => _shop.CacheFileIn(TemporaryFolder);

   public virtual async ValueTask InitializeAsync()
   {
      await _shop.CreateAsync();
      Directory.CreateDirectory(TemporaryFolder);
   }

   Task IgnoreTemporaryFolderAsync() =>
      File.AppendAllTextAsync(Path.Combine(_shop.Main, ".gitignore"), "/Temp/\n");

   async Task WatchAsync(SourceIndexConfig config)
   {
      _index = await FolderIndex.StartAsync(config, TemporaryFolder);
      await _index.CatchUpAsync();
      _index.GetDiagnostics().Must().BeEmpty();
   }

   async Task ScanDifferentContentsAsync()
   {
      await _shop.MoveMethodInLinkedWorktree();
      await _index!.CatchUpAsync();
   }

   public class that_git_ignores : When_a_watched_folder_contains_the_temporary_folder
   {
      public override async ValueTask InitializeAsync()
      {
         await base.InitializeAsync();
         await IgnoreTemporaryFolderAsync();
         await WatchAsync(_shop.Config);
      }

      [XF] public void the_first_scan_saves_the_cache() => File.Exists(CacheFile).Must().BeTrue();

      [XF] public async Task a_restart_reuses_the_cache_without_rewriting_it()
      {
         _index!.Dispose();
         var marker = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
         File.SetLastWriteTimeUtc(CacheFile, marker);
         await WatchAsync(_shop.Config);
         File.GetLastWriteTimeUtc(CacheFile).Must().Be(marker);
         _index.ForDirectory(_shop.Main).Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(7, 16));
      }

      [XF] public async Task saving_the_cache_neither_links_to_it_nor_refreshes_a_view()
      {
         var context = _index!.ForDirectory(_shop.Main);
         var saved = await File.ReadAllBytesAsync(CacheFile);
         var refreshes = 0;
         context.Changed += () => Interlocked.Increment(ref refreshes);

         // A view needs no refresh when a method only moves, so any refresh would come from saving the cache.
         await ScanDifferentContentsAsync();
         (await File.ReadAllBytesAsync(CacheFile)).SequenceEqual(saved).Must().BeFalse();

         // Notifications arrive in order, so the index knows of the saved cache once it knows of this file.
         await new OpenMessage(context, "Refund").RefreshAfter(
            () => File.WriteAllText(Path.Combine(_shop.Main, "Refunds.cs"), "class Refund {}"),
            () => context.Resolve("Refund").Any());
         refreshes.Must().Be(1);
         context.Resolve(Path.GetFileName(CacheFile)).Must().BeEmpty();
      }

      [XF] public async Task an_unreadable_cache_is_no_issue_once_git_stops_ignoring_the_folder()
      {
         _index!.Dispose();
         await Git.Run(_shop.Main, "checkout", "--quiet", "--", ".gitignore");
         await using var locked = File.Open(CacheFile, FileMode.Open, FileAccess.Read, FileShare.None);
         await WatchAsync(_shop.Config);
         _index.GetDiagnostics().Must().BeEmpty();
      }
   }

   public class that_git_does_not_ignore : When_a_watched_folder_contains_the_temporary_folder
   {
      public override async ValueTask InitializeAsync()
      {
         await base.InitializeAsync();
         await WatchAsync(_shop.Config);
      }

      [XF] public void the_first_scan_writes_nothing_there() => Directory.EnumerateFileSystemEntries(TemporaryFolder).Must().BeEmpty();

      [XF] public async Task a_later_scan_writes_nothing_there()
      {
         await ScanDifferentContentsAsync();
         Directory.EnumerateFileSystemEntries(TemporaryFolder).Must().BeEmpty();
      }
   }

   public class that_has_been_deleted : When_a_watched_folder_contains_the_temporary_folder
   {
      public override async ValueTask InitializeAsync()
      {
         await base.InitializeAsync();
         Directory.Delete(TemporaryFolder);
         await WatchAsync(_shop.Config);
      }

      [XF] public void scanning_does_not_create_it_again() => Directory.Exists(TemporaryFolder).Must().BeFalse();
   }

   public class that_git_ignores_while_the_folder_of_the_cache_is_watched_too : When_a_watched_folder_contains_the_temporary_folder
   {
      string CacheFolder => Path.GetDirectoryName(CacheFile)!;

      public override async ValueTask InitializeAsync()
      {
         await base.InitializeAsync();
         await IgnoreTemporaryFolderAsync();
         Directory.CreateDirectory(CacheFolder);
         await WatchAsync(new SourceIndexConfig([.. _shop.Config.Folders, new(CacheFolder)]));
      }

      [XF] public void nothing_is_written_there() => Directory.EnumerateFileSystemEntries(CacheFolder).Must().BeEmpty();
   }

   public ValueTask DisposeAsync()
   {
      _index?.Dispose();
      _shop.Dispose();
      return ValueTask.CompletedTask;
   }
}
