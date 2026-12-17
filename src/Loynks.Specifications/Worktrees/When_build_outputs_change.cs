using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_build_outputs_change
{
   [XF] public async Task a_source_saved_among_ignored_outputs_becomes_visible_without_an_explicit_scan()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      await File.AppendAllTextAsync(Path.Combine(shop.Linked, ".gitignore"), "/obj/\n");
      var output = Directory.CreateDirectory(Path.Combine(shop.Linked, "obj", "Debug", "net11.0"));
      var source = Path.Combine(shop.Linked, "NewOrder.cs");
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(shop.Linked);
      var view = new OpenMessage(context, "NewOrder Generated");

      var links = await view.RefreshAfter(() =>
      {
         var generated = Path.Combine(output.FullName, "Generated.cs");
         File.WriteAllText(generated, "class Generated {}");
         for (var i = 0; i < 400; i++)
         {
            if (i == 200) File.WriteAllText(source, "class NewOrder {}");
            File.SetLastWriteTimeUtc(generated, DateTime.UnixEpoch.AddSeconds(i));
         }
      }, () => context.Resolve("NewOrder").Any());

      links.Single().Resolve().Single().FilePath.Must().Be(source);
      await index.CatchUpAsync();
      context.Resolve("Generated").Must().BeEmpty();
      index.ForDirectory(shop.Main).Resolve("NewOrder").Must().BeEmpty();
   }

   [XF] public async Task stopping_and_restarting_releases_the_watch_on_each_root()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      for (var i = 0; i < 5; i++)
      {
         using var index = await SourceIndex.WatchAsync(shop.Config);
         await index.CatchUpAsync();
         index.ForDirectory(shop.Main).Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(7, 16));
      }
   }
}
