using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Searching;

public abstract class When_searching_the_shop_for_files(IndexedShop shop, string typed) : IAsyncLifetime
{
   readonly ILinkContext _context = shop.Context;
   SearchResult _result = null!;
   IEnumerable<string> References => _result.Hits.Select(it => it.Reference);

   public async ValueTask InitializeAsync() => _result = await _context.SearchFilesAsync(typed, 100);
   public ValueTask DisposeAsync() => ValueTask.CompletedTask;

   public class by_the_start_of_a_filename(IndexedShop shop) : When_searching_the_shop_for_files(shop, "purch")
   {
      [XF] public void that_file_comes_before_one_with_the_word_later_in_its_filename() =>
         References.Take(2).Must().SequenceEqual(["Shop.Purchasing/Purchases.cs", "Shop.Purchasing/Shop.Purchasing.csproj"]);
      [XF] public void the_other_files_in_the_folder_with_that_word_come_last() =>
         References.Skip(2).Must(it => it.Count() == 5 && it.All(path => path.StartsWith("Shop.Purchasing/", StringComparison.Ordinal)));
      [XF] public void the_hits_are_files() => _result.Hits.Select(it => it.Kind).Distinct().Single().Must().BeExactType<LinkKind.File>();
      [XF] public void the_place_has_its_absolute_path() =>
         _result.Hits[0].Places.Single().Destinations.Single().FilePath.Must().Be(IndexedShop.File("Shop.Purchasing/Purchases.cs"));
   }

   public class by_a_filename_in_two_folders(IndexedShop shop) : When_searching_the_shop_for_files(shop, "terms.md")
   {
      [XF] public void each_file_is_a_hit_with_the_shorter_path_first() =>
         References.Must().SequenceEqual(["Shop.Sales/Terms.md", "Shop.Purchasing/Terms.md"]);
   }

   public class by_a_path(IndexedShop shop) : When_searching_the_shop_for_files(shop, "Shop.Sal/Ter")
   {
      [XF] public void the_folder_narrows_the_search() => References.Must().SequenceEqual(["Shop.Sales/Terms.md"]);
   }

   public class by_a_path_with_backslashes_from_the_current_folder(IndexedShop shop) : When_searching_the_shop_for_files(shop, @".\Shop.Sales\Terms")
   {
      [XF] public void the_file_is_found() => References.Must().SequenceEqual(["Shop.Sales/Terms.md"]);
   }

   public class by_a_folder(IndexedShop shop) : When_searching_the_shop_for_files(shop, "Shop Docs/")
   {
      [XF] public void the_files_in_it_are_found() =>
         References.Must().SequenceEqual(["Shop Docs/Return", "Shop Docs/Policy.md", "Shop Docs/Return Policy.md"]);
   }

   public class by_a_filename_whose_folder_repeats_elsewhere(IndexedShop shop) : When_searching_the_shop_for_files(shop, "Basics")
   {
      [XF] public void the_references_have_more_of_the_path() =>
         References.Must().SequenceEqual(["Shop.Sales/Manual/Basics.md", "Shop.Purchasing/Manual/Basics.md"]);
   }

   public class before_typing_anything(IndexedShop shop) : When_searching_the_shop_for_files(shop, "")
   {
      [XF] public void every_file_is_found() => _result.TotalCount.Must().Be(19);
      [XF] public async Task each_reference_links_to_the_place_of_its_hit() => await _result.Hits.MustLinkIn(_context);
   }
}
