using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public class When_a_reference_spans_checkouts(ShopWorktrees shop)
{
   readonly ShopWorktrees _shop = shop;
   ILinkContext Main => _shop.In(_shop.Main);

   [XF] public async Task an_exact_local_match_still_exposes_the_other_worktree_at_its_own_line()
   {
      var reference = (await Main.FindLinksAsync("See Order.Save.")).Single();
      reference.Range.Must().Be(4..14);
      reference.LocalLinks.Single().Link.Resolve().Single().Position!.Value.Line.Must().Be(7);
      var matches = reference.ResolveAll();
      matches.Select(it => it.Root).Must().ContainExactlyInAnyOrder([_shop.Main, _shop.Linked, _shop.Nested]);
      matches.Single(it => it.IsLocal).Root.Must().Be(_shop.Main);
      matches.Single(it => it.Root == _shop.Linked).Destinations.Single().Position!.Value.Line.Must().Be(47);
      matches.Single(it => it.Root == _shop.Nested).Destinations.Count.Must().Be(2);
   }

   [XF] public async Task a_whole_match_elsewhere_keeps_the_local_fragments_in_message_coordinates()
   {
      const string text = "See Shop.Sales.Order.";
      var reference = (await Main.FindLinksAsync(text)).Single();
      reference.Range.Must().Be(4..20);
      reference.Text.Must().Be("Shop.Sales.Order");
      reference.LocalLinks.Select(it => text[it.Range]).Must().SequenceEqual(["Shop", "Order"]);
      var matches = reference.ResolveAll();
      matches.Single(it => it.Root == _shop.Nested).Range.Must().Be(4..20);
      matches.Where(it => it.IsLocal).Select(it => it.Range).Must().ContainExactlyInAnyOrder([4..8, 15..20]);
      matches.Where(it => it.Root == _shop.Linked).Select(it => it.Range).Must().ContainExactlyInAnyOrder([4..8, 15..20]);
   }

   [XF] public async Task a_namespace_has_one_location_in_each_checkout_including_the_local_nested_one()
   {
      var reference = (await _shop.In(_shop.Linked).FindLinksAsync("Shop")).Single();
      var all = reference.ResolveAll();
      all.Where(it => it.IsLocal).Select(it => it.Root).Must().ContainExactlyInAnyOrder([_shop.Linked, _shop.Nested]);
      all.Single(it => !it.IsLocal).Root.Must().Be(_shop.Main);
      all.Select(it => it.Destinations.Single().Kind).All(it => it is LinkKind.Namespace).Must().BeTrue();
   }

   [XF] public async Task the_only_match_can_be_a_file_outside_the_local_checkout()
   {
      var reference = (await Main.FindLinksAsync(@"See Shop.Sales\Orders.cs:9.")).Single();
      reference.LocalLinks.Must().BeEmpty();
      reference.Kinds.Single().Must().BeExactType<LinkKind.File>();
      var match = reference.ResolveAll().Single();
      match.Root.Must().Be(_shop.Nested);
      match.IsLocal.Must().BeFalse();
      match.Destinations.Single().Position!.Value.Line.Must().Be(9);
   }

   [XF] public async Task an_explicit_relative_path_stays_anchored() =>
      (await Main.FindLinksAsync("./Shop.Sales/Orders.cs")).Must().BeEmpty();

   [XF] public async Task the_same_file_in_three_checkouts_keeps_its_position_and_actual_root()
   {
      var link = (await Main.FindLinksAsync("MANUAL/Basics.md:123")).Single();
      var all = link.ResolveAll();
      all.Select(it => it.Root).Must().ContainExactlyInAnyOrder([_shop.Main, _shop.Linked, _shop.Nested]);
      all.All(it => it.Destinations.Single().Position?.Line == 123).Must().BeTrue();
   }
}
