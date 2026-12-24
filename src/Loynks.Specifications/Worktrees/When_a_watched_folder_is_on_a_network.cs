using System.Diagnostics;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_a_watched_folder_is_on_a_network
{
   [XF] public async Task each_new_class_links_after_the_next_update()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.KeepOutEnclosingCheckoutAsync();
      Directory.CreateDirectory(shop.Main);
      // Windows shares each drive with the machine's administrators, here over the loopback network.
      var folder = @"\\localhost\" + shop.Main.Replace(':', '$');
      Assert.SkipUnless(Directory.Exists(folder), $"This account can't open {folder}.");

      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(folder)]) { UpdateInterval = TimeSpan.FromMilliseconds(50) });
      await index.CatchUpAsync();
      var context = index.ForDirectory(folder);
      var elapsed = Stopwatch.StartNew();
      foreach (var type in new[] { "Refund", "Invoice", "Receipt", "Coupon" })
      {
         var links = await new OpenMessage(context, type).RefreshAfter(
            () => File.WriteAllText(Path.Combine(shop.Main, type + ".cs"), $"class {type} {{}}"),
            () => context.Resolve(type).Any());
         links.Single().Resolve().Single().FilePath.Must().Be(Path.Combine(folder, type + ".cs"));
      }

      // Without notifications the index would reopen the folder and reread everything every 2 seconds, and see one class each time.
      elapsed.Elapsed.Must().BeLessThan(TimeSpan.FromSeconds(4));
   }
}
