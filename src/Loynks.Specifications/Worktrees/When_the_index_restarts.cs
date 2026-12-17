using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_the_index_restarts : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _shop = new();
   IReadOnlyList<Destination> _original = null!;

   static readonly string[] References =
   [
      "Order.Save", "Order.Send", "Price", "Basket", "Basket()", "Basket.operator +", "Basket.this[]",
      "Purchases.cs", "Basket.cs", "Cart.cs", "Pricing.cs", "Shop.Purchasing", "Additional"
   ];

   public async ValueTask InitializeAsync()
   {
      await _shop.CreateAsync();
      _original = await ReadBothAsync();
   }

   [XF] public async Task it_rechecks_working_bytes_paths_and_ignore_rules()
   {
      var folder = Path.Combine(_shop.Linked, "Shop.Purchasing");
      var file = Path.Combine(folder, "Purchases.cs");
      var timestamp = File.GetLastWriteTimeUtc(file);
      var size = new FileInfo(file).Length;
      var text = await File.ReadAllTextAsync(file);
      await File.WriteAllTextAsync(file, text.Replace("void Save()", "void Send()", StringComparison.Ordinal));
      File.SetLastWriteTimeUtc(file, timestamp);
      new FileInfo(file).Length.Must().Be(size);
      File.GetLastWriteTimeUtc(file).Must().Be(timestamp);
      File.Move(Path.Combine(folder, "Basket.cs"), Path.Combine(folder, "Cart.cs"));
      File.Delete(Path.Combine(folder, "Pricing.cs"));
      await File.WriteAllTextAsync(Path.Combine(folder, "Additional.cs"), "class Additional {}");

      var restarted = await ReadBothAsync();
      var save = restarted.Single(it => it.Declaration == "Shop.Purchasing.Order.Save()");
      save.FilePath.Must().Be(Path.Combine(_shop.Main, "Shop.Purchasing", "Purchases.cs"));
      restarted.Single(it => it.Declaration == "Shop.Purchasing.Order.Send()").FilePath.Must().Be(file);
      restarted.Count(it => it.Declaration == "Shop.Pricing.Price").Must().Be(1);
      restarted.Any(it => it.Declaration == "Shop.Purchasing.Basket" &&
                          it.FilePath == Path.Combine(folder, "Cart.cs")).Must().BeTrue();
      restarted.Any(it => it.Declaration == "Additional").Must().BeTrue();
      restarted.Must().ContainExactlyInAnyOrder(await ReadWithoutCacheAsync());

      await File.AppendAllTextAsync(Path.Combine(_shop.Linked, ".gitignore"), "Additional.cs\n");
      var afterIgnore = await ReadBothAsync();
      afterIgnore.Any(it => it.Declaration == "Additional").Must().BeFalse();
      afterIgnore.Must().ContainExactlyInAnyOrder(await ReadWithoutCacheAsync());
   }

   [XF] public async Task a_missing_cache_is_recreated()
   {
      var clean = await ReadWithoutCacheAsync();
      clean.Must().ContainExactlyInAnyOrder(_original);
      File.Exists(_shop.CacheFile).Must().BeTrue();
   }

   [XF] public async Task unchanged_contents_reuse_the_cache_without_rewriting_it()
   {
      var marker = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
      File.SetLastWriteTimeUtc(_shop.CacheFile, marker);
      (await ReadBothAsync()).Must().ContainExactlyInAnyOrder(_original);
      File.GetLastWriteTimeUtc(_shop.CacheFile).Must().Be(marker);
   }

   [XF] public async Task nested_types_still_precede_types_in_child_namespaces_after_a_restart()
   {
      using var index = await SourceIndex.WatchAsync(_shop.Config);
      await index.CatchUpAsync();
      var types = index.ForDirectory(_shop.Main).TypesInNamespace("Pricing");
      types.TakeLast(3).All(it => it.Declaration == "Shop.Pricing.Campaigns.Offer").Must().BeTrue();
      types.Take(4).Any(it => it.Declaration == "Shop.Pricing.Price.Currency").Must().BeTrue();
   }

   [XF] public Task an_unknown_version_is_replaced() => DamageAndRestartAsync(0);
   [XF] public Task corrupted_declaration_data_is_replaced() => DamageAndRestartAsync(^1);

   [XF] public async Task a_truncated_cache_is_rebuilt()
   {
      await File.WriteAllBytesAsync(_shop.CacheFile, [1, 2, 3]);
      (await ReadBothAsync()).Must().ContainExactlyInAnyOrder(_original);
      (new FileInfo(_shop.CacheFile).Length > 3).Must().BeTrue();
   }

   [XF] public async Task a_locked_cache_does_not_prevent_a_complete_scan()
   {
      using (File.Open(_shop.CacheFile, FileMode.Open, FileAccess.Read, FileShare.None))
      {
         using var index = await SourceIndex.WatchAsync(_shop.Config);
         await index.CatchUpAsync();
         index.ForDirectory(_shop.Main).Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(7, 16));
         index.GetDiagnostics().Single().Path.Must().Be(_shop.CacheFile);
      }
      (await ReadBothAsync()).Must().ContainExactlyInAnyOrder(_original);
   }

   async Task DamageAndRestartAsync(Index offset)
   {
      var bytes = await File.ReadAllBytesAsync(_shop.CacheFile);
      bytes[offset] ^= 1;
      await File.WriteAllBytesAsync(_shop.CacheFile, bytes);
      (await ReadBothAsync()).Must().ContainExactlyInAnyOrder(_original);
      (await File.ReadAllBytesAsync(_shop.CacheFile)).SequenceEqual(bytes).Must().BeFalse();
   }

   async Task<IReadOnlyList<Destination>> ReadWithoutCacheAsync()
   {
      File.Exists(_shop.CacheFile).Must().BeTrue();
      File.Delete(_shop.CacheFile);
      return await ReadBothAsync();
   }

   async Task<IReadOnlyList<Destination>> ReadBothAsync()
   {
      using var index = await SourceIndex.WatchAsync(_shop.Config);
      await index.CatchUpAsync();
      index.GetDiagnostics().Must().BeEmpty();
      return new[] { _shop.Main, _shop.Linked }.SelectMany(root =>
         References.SelectMany(index.ForDirectory(root).Resolve)).ToArray();
   }

   public ValueTask DisposeAsync()
   {
      _shop.Dispose();
      return ValueTask.CompletedTask;
   }
}
