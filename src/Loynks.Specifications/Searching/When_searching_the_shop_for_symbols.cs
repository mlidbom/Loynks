using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Searching;

public abstract class When_searching_the_shop_for_symbols(IndexedShop shop, string typed, int maxHits = 100) : IAsyncLifetime
{
   readonly ILinkContext _context = shop.Context;
   SearchResult _result = null!;
   IEnumerable<string?> Fnames => _result.Hits.Select(it => it.Fname);
   IEnumerable<string> References => _result.Hits.Select(it => it.Reference);

   public async ValueTask InitializeAsync() => _result = await _context.SearchSymbolsAsync(typed, maxHits);
   public ValueTask DisposeAsync() => ValueTask.CompletedTask;

   public class by_the_starts_of_its_words(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "ProdC")
   {
      [XF] public void only_that_symbol_is_found() => Fnames.Must().SequenceEqual(["Shop.Pricing.ProductCode"]);
      [XF] public void the_reference_is_its_qname() => References.Must().SequenceEqual(["Pricing.ProductCode"]);
      [XF] public void the_kind_is_known() => _result.Hits.Single().Kind.Must().BeExactType<LinkKind.Symbol.Type.RecordStruct>();
      [XF] public void its_only_place_is_local() => _result.Hits.Single().Places.Single().IsLocal.Must().BeTrue();
      [XF] public void the_place_has_its_declaration() =>
         _result.Hits.Single().Places.Single().Destinations.Single().Must().Be(
            new Destination(new LinkKind.Symbol.Type.RecordStruct(), IndexedShop.File("Shop.Purchasing/Pricing.cs"),
                            new FilePosition(8, 31), "Shop.Pricing.ProductCode"));
   }

   public class in_lower_case(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "prodc")
   {
      [XF] public void it_is_found() => Fnames.Must().SequenceEqual(["Shop.Pricing.ProductCode"]);
   }

   public class by_letters_from_the_middle_of_a_word(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "roduct")
   {
      [XF] public void nothing_is_found() => _result.Hits.Must().BeEmpty();
   }

   public class by_the_word_after_the_I_of_an_interface(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "PriceL")
   {
      [XF] public void the_interface_is_found() => Fnames.Must().SequenceEqual(["Shop.Pricing.IPriceList"]);
   }

   public class by_an_sname_that_two_classes_share(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Order")
   {
      [XF] public void those_classes_come_before_a_longer_name() =>
         Fnames.Must().SequenceEqual(["Shop.Sales.Order", "Shop.Purchasing.Order", "Shop.Purchasing.OrderState"]);
      [XF] public void each_reference_fits_only_one_of_them() =>
         References.Must().SequenceEqual(["Sales.Order", "Purchasing.Order", "Purchasing.OrderState"]);
   }

   public class by_a_qualified_name(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Sal.Ord")
   {
      [XF] public void the_namespace_narrows_the_search() => Fnames.Must().SequenceEqual(["Shop.Sales.Order"]);
   }

   public class by_a_qualified_name_that_leaves_out_a_level(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Sales.Save")
   {
      [XF] public void the_method_of_the_type_between_them_is_found() => Fnames.Must().SequenceEqual(["Shop.Sales.Order.Save"]);
   }

   public class by_a_type_and_a_dot(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Quantity.")
   {
      [XF] public void its_members_are_found() => Fnames.Must().SequenceEqual(["Shop.Pricing.Quantity.Units"]);
   }

   public class by_the_sname_of_overloaded_methods(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Save")
   {
      [XF] public void the_whole_name_comes_first_then_its_start_then_a_later_word() =>
         _result.Hits.Select(it => it.Fname!.Split('.').Last()).Must().SequenceEqual(["Save", "Save", "Saved", "SavedToStore", "IsSaved"]);
      [XF] public void the_overloads_share_a_hit() =>
         _result.Hits.Single(it => it.Fname == "Shop.Sales.Order.Save").Places.Single().Destinations.Select(it => it.Declaration)
                .Must().SequenceEqual(["Shop.Sales.Order.Save()", "Shop.Sales.Order.Save(string reason)"]);
      [XF] public void a_shared_qname_gets_more_of_the_namespace() =>
         References.Take(2).Must().SequenceEqual(["Sales.Order.Save", "Purchasing.Order.Save"]);
      [XF] public void an_unshared_qname_is_enough() => References.Last().Must().Be("Order.IsSaved");
   }

   public class for_two_hits_at_most(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Save", maxHits: 2)
   {
      [XF] public void the_best_two_are_returned() =>
         Fnames.Must().SequenceEqual(["Shop.Sales.Order.Save", "Shop.Purchasing.Order.Save"]);
      [XF] public void the_total_includes_the_others() => _result.TotalCount.Must().Be(5);
   }

   public class by_a_nested_class(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Line")
   {
      [XF] public void the_type_around_it_qualifies_the_reference() => References.First().Must().Be("Order.Line");
   }

   public class by_a_namespace(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Pricing")
   {
      [XF] public void it_is_found() => Fnames.Must().SequenceEqual(["Shop.Pricing"]);
      [XF] public void it_has_one_destination_as_when_it_is_resolved() =>
         _result.Hits.Single().Places.Single().Destinations.Must().SequenceEqual(_context.Resolve("Shop.Pricing"));
   }

   public class by_a_type_with_a_different_kind_in_each_branch(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Offer")
   {
      [XF] public void each_kind_is_a_hit() =>
         _result.Hits.Select(it => it.Kind).Must().ContainExactlyInAnyOrder(
            [new LinkKind.Symbol.Type.RecordClass(), new LinkKind.Symbol.Type.RecordStruct(), new LinkKind.Symbol.Type.Class()]);
      [XF] public void they_have_the_same_reference() => References.Distinct().Must().SequenceEqual(["Campaigns.Offer"]);
   }

   public class by_a_class_that_declares_constructors(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Basket")
   {
      [XF] public void the_class_and_the_conversion_to_it_are_found_without_the_constructors() =>
         Fnames.Must().SequenceEqual(["Shop.Purchasing.Basket", "Shop.Purchasing.Basket.explicit operator Basket"]);
   }

   public class by_a_class_and_an_opening_parenthesis(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Basket(")
   {
      [XF] public void the_constructor_comes_first_and_the_static_one_and_the_finalizer_are_found() =>
         Fnames.Take(4).Must().SequenceEqual(
            ["Shop.Purchasing.Basket()", "Shop.Purchasing.Basket", "~Shop.Purchasing.Basket()", "static Shop.Purchasing.Basket()"]);
      [XF] public void the_references_are_written_as_they_link() =>
         References.Take(4).Must().SequenceEqual(["Basket()", "Purchasing.Basket", "~Basket()", "static Basket()"]);
      [XF] public async Task each_of_them_links() => await _result.Hits.MustLinkIn(_context);
   }

   public class before_typing_anything(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "", maxHits: 1000)
   {
      [XF] public void everything_but_constructors_and_finalizers_is_found() =>
         _result.Hits.Must(it => it.Count == _result.TotalCount && it.Count > 40 && !it.Any(hit => hit.Fname!.EndsWith("()", StringComparison.Ordinal)));
      [XF] public async Task each_reference_links_to_the_places_of_its_hit() => await _result.Hits.MustLinkIn(_context);
   }
}
