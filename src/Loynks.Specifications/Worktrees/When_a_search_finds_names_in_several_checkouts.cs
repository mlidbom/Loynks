using Compze.Must;
using Compze.xUnitBDD;
using Loynks.Specifications.Searching;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public class When_a_search_finds_names_in_several_checkouts(ShopWorktrees shop)
{
   readonly ShopWorktrees _shop = shop;
   ILinkContext Main => _shop.In(_shop.Main);

   [XF] public async Task a_symbol_in_two_worktrees_is_one_hit_with_the_local_place_first()
   {
      var hit = (await Main.SearchSymbolsAsync("Purchasing.Order.Save", 1)).Hits.Single();
      hit.Places.Select(it => (it.Root, it.IsLocal)).Must().SequenceEqual([(_shop.Main, true), (_shop.Linked, false)]);
      hit.Places.Select(it => it.Destinations.Single().Position!.Value.Line).Must().SequenceEqual([7, 47]);
   }

   [XF] public async Task the_local_place_is_first_from_the_other_worktree_too()
   {
      var hit = (await _shop.In(_shop.Linked).SearchSymbolsAsync("Purchasing.Order.Save", 1)).Hits.Single();
      hit.Places.Select(it => (it.Root, it.IsLocal)).Must().SequenceEqual([(_shop.Linked, true), (_shop.Main, false)]);
   }

   [XF] public async Task a_symbol_only_elsewhere_comes_after_a_longer_local_fname()
   {
      var hits = (await Main.SearchSymbolsAsync("Order", 2)).Hits;
      hits.Select(it => (it.Fname, it.IsLocal)).Must().SequenceEqual([("Shop.Purchasing.Order", true), ("Shop.Sales.Order", false)]);
      hits[1].Places.Single().Root.Must().Be(_shop.Nested);
   }

   [XF] public async Task a_symbol_only_elsewhere_still_makes_a_shared_qname_longer() =>
      (await Main.SearchSymbolsAsync("Save", 1)).Hits.Single().Reference.Must().Be("Purchasing.Order.Save");

   [XF] public async Task a_file_at_the_same_path_in_two_worktrees_is_one_hit()
   {
      var hit = (await Main.SearchFilesAsync("Purchases.cs", 10)).Hits.Single();
      hit.Reference.Must().Be("Shop.Purchasing/Purchases.cs");
      hit.Places.Select(it => it.Destinations.Single().FilePath).Must().SequenceEqual(
         [Path.Combine(_shop.Main, "Shop.Purchasing", "Purchases.cs"), Path.Combine(_shop.Linked, "Shop.Purchasing", "Purchases.cs")]);
   }

   [XF] public async Task a_file_at_the_same_path_in_another_repository_is_a_hit_of_its_own()
   {
      var hits = (await Main.SearchFilesAsync(".gitignore", 10)).Hits;
      hits.Must().HaveCount(2);
      hits[0].Places.Select(it => it.Root).Must().SequenceEqual([_shop.Main, _shop.Linked]);
      hits[1].Places.Select(it => it.Root).Must().SequenceEqual([_shop.Nested]);
   }

   [XF] public async Task a_file_at_the_root_is_referred_to_from_the_working_directory_when_its_filename_is_not_unique()
   {
      (await Main.SearchFilesAsync(".gitignore", 1)).Hits.Single().Reference.Must().Be("./.gitignore");
      var subfolder = _shop.In(Path.Combine(_shop.Main, "Shop.Purchasing"));
      (await subfolder.SearchFilesAsync(".gitignore", 1)).Hits.Single().Reference.Must().Be("../.gitignore");
   }

   [XF] public async Task such_a_file_only_elsewhere_is_referred_to_by_its_absolute_path()
   {
      var hits = (await _shop.In(_shop.Nested).SearchFilesAsync(".gitignore", 10)).Hits;
      hits.Select(it => (it.IsLocal, it.Reference)).Must().SequenceEqual(
         [(true, "./.gitignore"), (false, Path.Combine(_shop.Main, ".gitignore"))]);
   }

   [XF] public async Task the_folder_of_a_nested_checkout_is_part_of_the_path()
   {
      var hit = (await _shop.In(_shop.Linked).SearchFilesAsync("Sales/Orders", 10)).Hits.Single();
      hit.Reference.Must().Be("Shop.Sales/Orders.cs");
      hit.Places.Single().Must(it => it.Root == _shop.Nested && it.IsLocal);
   }

   [XF] public async Task each_reference_links_to_the_places_of_its_hit()
   {
      await (await Main.SearchFilesAsync("", 1000)).Hits.MustLinkIn(Main);
      await (await Main.SearchSymbolsAsync("", 1000)).Hits.MustLinkIn(Main);
   }
}
