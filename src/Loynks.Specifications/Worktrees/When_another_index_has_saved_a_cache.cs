using Compze.Must;
using Compze.xUnitBDD;
using Loynks.Indexing;
using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Indexes of different folders save their caches side by side. Only an index of the same folders uses a cache again.</summary>
public class When_another_index_has_saved_a_cache : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _shop = new();
   string _otherCache = null!;

   string TemporaryFolder => _shop.OutsideBoth;
   string CacheFile => _shop.CacheFileIn(TemporaryFolder);
   SourceIndexConfig OtherConfig => new([new(_shop.Main)]);

   public virtual async ValueTask InitializeAsync()
   {
      await _shop.CreateAsync();
      Directory.CreateDirectory(TemporaryFolder);
      await ScanAsync(OtherConfig);
      _otherCache = Directory.EnumerateFiles(Path.GetDirectoryName(CacheFile)!).Single();
   }

   async Task<SourceIndex> WatchAsync(SourceIndexConfig config)
   {
      var index = await FolderIndex.StartAsync(config, TemporaryFolder);
      await index.CatchUpAsync();
      index.GetDiagnostics().Must().BeEmpty();
      return index;
   }

   async Task ScanAsync(SourceIndexConfig config) => (await WatchAsync(config)).Dispose();

   static void SetLastUse(string cache, int daysAgo) => File.SetLastWriteTimeUtc(cache, DateTime.UtcNow.AddDays(-daysAgo));

   public class that_was_last_used_13_days_ago : When_another_index_has_saved_a_cache
   {
      public override async ValueTask InitializeAsync()
      {
         await base.InitializeAsync();
         SetLastUse(_otherCache, daysAgo: 13);
      }

      [XF] public async Task saving_a_cache_keeps_it()
      {
         await ScanAsync(_shop.Config);
         File.Exists(CacheFile).Must().BeTrue();
         File.Exists(_otherCache).Must().BeTrue();
      }
   }

   public class that_was_last_used_15_days_ago : When_another_index_has_saved_a_cache
   {
      public override async ValueTask InitializeAsync()
      {
         await base.InitializeAsync();
         SetLastUse(_otherCache, daysAgo: 15);
      }

      [XF] public async Task saving_a_cache_deletes_it()
      {
         await ScanAsync(_shop.Config);
         File.Exists(CacheFile).Must().BeTrue();
         File.Exists(_otherCache).Must().BeFalse();
      }

      [XF] public async Task saving_a_cache_keeps_it_if_the_other_index_has_restarted_since()
      {
         await ScanAsync(OtherConfig);
         await ScanAsync(_shop.Config);
         File.Exists(CacheFile).Must().BeTrue();
         File.Exists(_otherCache).Must().BeTrue();
      }

      [XF] public async Task saving_a_cache_deletes_an_equally_old_unfinished_one()
      {
         var unfinished = _otherCache + "." + Guid.NewGuid().ToString("N");
         File.Move(_otherCache, unfinished);
         await ScanAsync(_shop.Config);
         File.Exists(unfinished).Must().BeFalse();
      }

      [XF] public async Task the_other_index_saves_it_again_if_it_was_deleted_while_that_index_runs()
      {
         using var other = await WatchAsync(OtherConfig);
         SetLastUse(_otherCache, daysAgo: 15);
         await ScanAsync(_shop.Config);
         File.Exists(_otherCache).Must().BeFalse();

         await other.CatchUpAsync();
         File.Exists(_otherCache).Must().BeTrue();
      }
   }

   public ValueTask DisposeAsync()
   {
      _shop.Dispose();
      return ValueTask.CompletedTask;
   }
}
