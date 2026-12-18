using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public class When_opening_a_namespace(ShopWorktrees shop)
{
   readonly ShopWorktrees _shop = shop;
   ILinkContext Context => _shop.In(_shop.Linked);

   [XF] public void the_shortest_path_opens_at_the_matching_segment() =>
      Context.Resolve("Shop.Pricing").Single().Must().Be(new Destination(new LinkKind.Namespace(),
         Path.Combine(_shop.Linked, "Shop.Purchasing", "Quotes.cs"), new FilePosition(1, 16), "Shop.Pricing"));

   [XF] public void namespace_case_matters() => Context.Resolve("pricing").Must().BeEmpty();

   [XF] public void the_same_namespace_in_a_nested_checkout_has_its_own_destination() =>
      Context.Resolve("Shop").Select(it => it.FilePath).Must().ContainExactlyInAnyOrder(
         [Path.Combine(_shop.Linked, "Shop.Purchasing", "Basket.cs"), Path.Combine(_shop.Nested, "When.cs")]);

   [XF] public void the_nested_repository_is_local_only_to_its_own_worktree()
   {
      _shop.In(_shop.Main).Resolve("Shop.Sales").Must().BeEmpty();
      Context.Resolve("Shop.Sales").Single().FilePath.Must().Be(Path.Combine(_shop.Nested, "When.cs"));
   }

   [XF] public async Task equal_lengths_use_ordinal_path_then_position_and_a_saved_link_tracks_the_winner()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      var a = Path.Combine(worktrees.Main, "A.cs");
      var b = Path.Combine(worktrees.Main, "B.cs");
      await File.WriteAllTextAsync(b, "namespace First.Area {}");
      await File.WriteAllTextAsync(a, """
         namespace First.Area.Detail {}
         namespace First.Area {}
         namespace Other.Area {}
         namespace Other.Areas {}
         """);
      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(worktrees.Main);
      var link = (await context.LocalLinksInAsync("Area")).Single().Link;
      link.Resolve().Must().ContainExactlyInAnyOrder(
      [
         new Destination(new LinkKind.Namespace(), a, new FilePosition(1, 17), "First.Area"),
         new Destination(new LinkKind.Namespace(), a, new FilePosition(3, 17), "Other.Area")
      ]);
      File.Delete(a);
      await index.CatchUpAsync();
      link.Resolve().Single().FilePath.Must().Be(b);
   }
}
