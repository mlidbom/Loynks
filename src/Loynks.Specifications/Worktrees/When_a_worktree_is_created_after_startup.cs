using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_a_worktree_is_created_after_startup
{
   [XF] public async Task an_open_view_sees_the_checkout_appear_and_disappear_under_a_watched_parent()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateMainAsync();
      var parent = Directory.CreateDirectory(shop.Linked).FullName;
      await shop.KeepOutEnclosingCheckoutAsync();
      var checkout = Path.Combine(parent, "new-checkout");
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var main = index.ForDirectory(shop.Main);
      var reference = (await main.FindLinksAsync("Order.Save")).Single();
      var original = reference.LocalLinks.Single().Link;
      reference.ResolveAll().Single().Root.Must().Be(shop.Main);
      var destination = original.Resolve().Single();

      // A full reread of the main checkout would fail and lose this declaration.
      using var inaccessible = File.Open(destination.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
      var context = index.ForDirectory(Path.Combine(checkout, "Shop.Purchasing"));
      var view = new OpenMessage(context, "Order.Save Shop.slnx");
      (await view.LinksAsync()).Must().BeEmpty();

      var found = await view.RefreshAfterAsync(
         () => Git.Run(shop.Main, "worktree", "add", "--quiet", "--detach", checkout),
         () => context.Resolve("Order.Save").Any() && context.Resolve("Shop.slnx").Any());
      reference.ResolveAll().Single(it => !it.IsLocal).Root.Must().Be(checkout);
      var method = found.Single(it => it.Text == "Order.Save");
      method.Resolve().Single().FilePath.Must().Be(Path.Combine(checkout, "Shop.Purchasing", "Purchases.cs"));
      found.Single(it => it.Text == "Shop.slnx").Resolve().Single().FilePath.Must().Be(Path.Combine(checkout, "Shop.slnx"));
      original.Resolve().Single().Must().Be(destination);

      var gone = await view.RefreshAfterAsync(
         () => Git.Run(shop.Main, "worktree", "remove", checkout),
         () => !method.Resolve().Any() && !context.Resolve("Shop.slnx").Any());
      gone.Must().BeEmpty();
      reference.ResolveAll().Single().Root.Must().Be(shop.Main);
      method.Resolve().Must().BeEmpty();
      original.Resolve().Single().Must().Be(destination);
      index.GetDiagnostics().Must().BeEmpty();
   }

   [XF] public async Task links_follow_the_checkout_when_it_moves_to_another_folder()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateMainAsync();
      var parent = Directory.CreateDirectory(shop.Linked).FullName;
      await shop.KeepOutEnclosingCheckoutAsync();
      var first = Path.Combine(parent, "first");
      var second = Path.Combine(parent, "second");
      await Git.Run(shop.Main, "worktree", "add", "--quiet", "--detach", first);
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      const string text = "Order.Save Shop.slnx Shop.Purchasing";
      var main = index.ForDirectory(shop.Main);
      var references = await main.FindLinksAsync(text);
      references.Count.Must().Be(3);
      Checkouts().Must().SequenceEqual([first, first, first]);

      await new OpenMessage(main, text).RefreshAfterAsync(
         () => Git.Run(shop.Main, "worktree", "move", first, second),
         () => Checkouts().SequenceEqual([second, second, second]));
      references.All(it => it.ResolveAll().Count(match => match.IsLocal) == 1).Must().BeTrue();
      index.GetDiagnostics().Must().BeEmpty();

      string?[] Checkouts() => [.. references.SelectMany(it => it.ResolveAll()).Where(it => !it.IsLocal).Select(it => it.Root)];
   }

   [XF] public async Task opening_an_independent_index_leaves_the_original_links_usable()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var original = (await index.ForDirectory(shop.Main).LocalLinksInAsync("Order.Save")).Single().Link;
      var before = original.Resolve().Single();
      using var inaccessible = File.Open(before.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
      using var unrelated = new TemporaryShopWorktrees();
      await unrelated.CreateAsync();
      using (var second = await SourceIndex.WatchAsync(unrelated.Config))
      {
         await second.CatchUpAsync();
         second.ForDirectory(unrelated.Main).Resolve("Order.Save").Single().FilePath.Must().Be(
            Path.Combine(unrelated.Main, "Shop.Purchasing", "Purchases.cs"));
         original.Resolve().Single().Must().Be(before);
      }

      original.Resolve().Single().Must().Be(before);
      index.GetDiagnostics().Must().BeEmpty();
   }
}
