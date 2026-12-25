using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Searching;

public abstract class When_searching_the_shop_for_symbols(IndexedShop shop, string typed, int maxHits = 100,
                                                          Func<LinkKind, bool>? includesKind = null) : IAsyncLifetime
{
   readonly ILinkContext _context = shop.Context;
   SearchResult _result = null!;
   IEnumerable<string?> Fnames => _result.Hits.Select(it => it.Fname);
   IEnumerable<string> References => _result.Hits.Select(it => it.Reference);

   public async ValueTask InitializeAsync() => _result = await _context.SearchSymbolsAsync(typed, maxHits, includesKind);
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

   public class by_letters_from_the_middle_of_a_word(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "roductc")
   {
      [XF] public void it_is_found() => Fnames.First().Must().Be("Shop.Pricing.ProductCode");
   }

   public class by_the_word_after_the_I_of_an_interface(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "PriceL")
   {
      [XF] public void the_interface_is_found_and_then_its_member() =>
         Fnames.Must().SequenceEqual(["Shop.Pricing.IPriceList", "Shop.Pricing.IPriceList.Find"]);
   }

   public class by_an_sname_that_two_classes_share(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Order")
   {
      [XF] public void those_classes_come_before_a_longer_name() =>
         Fnames.Take(3).Must().SequenceEqual(["Shop.Sales.Order", "Shop.Purchasing.Order", "Shop.Purchasing.OrderState"]);
      [XF] public void each_reference_fits_only_one_of_them() =>
         References.Take(3).Must().SequenceEqual(["Sales.Order", "Purchasing.Order", "Purchasing.OrderState"]);
      [XF] public void what_the_types_with_that_text_contain_comes_last() =>
         _result.Hits.Skip(3).Select(it => it.Fname!.Split('.')[2]).Distinct().Must().ContainExactlyInAnyOrder(["Order", "OrderState"]);
   }

   public class by_a_qualified_name(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Sal.Ord")
   {
      [XF] public void the_class_in_that_namespace_comes_first() => Fnames.First().Must().Be("Shop.Sales.Order");
      [XF] public void only_what_that_class_contains_comes_after_it() =>
         Fnames.Skip(1).Must().SequenceEqual(["Shop.Sales.Order.Line", "Shop.Sales.Order.Id", "Shop.Sales.Order.Save", "Shop.Sales.Order.Status"]);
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
      [XF] public void it_comes_first() => Fnames.First().Must().Be("Shop.Pricing");
      [XF] public void everything_in_it_is_found() =>
         _result.Hits.Must(it => it.Count > 10 && it.Skip(1).All(hit => hit.Fname!.StartsWith("Shop.Pricing.", StringComparison.Ordinal)));
      [XF] public void it_has_one_destination_as_when_it_is_resolved() =>
         _result.Hits[0].Places.Single().Destinations.Must().SequenceEqual(_context.Resolve("Shop.Pricing"));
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
      [XF] public void the_class_and_the_conversion_to_it_come_first() =>
         Fnames.Take(2).Must().SequenceEqual(["Shop.Purchasing.Basket", "Shop.Purchasing.Basket.explicit operator Basket"]);
      [XF] public void its_other_members_are_found_without_the_constructors() =>
         Fnames.Skip(2).Must().ContainExactlyInAnyOrder(
            ["Shop.Purchasing.Basket.this[]", "Shop.Purchasing.Basket.Capacity", "Shop.Purchasing.Basket.Collected", "Shop.Purchasing.Basket._collected",
             "Shop.Purchasing.Basket.operator +", "Shop.Purchasing.Basket.operator /", "Shop.Purchasing.Basket.implicit operator int"]);
   }

   public class by_a_class_and_an_opening_parenthesis(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "Basket(")
   {
      [XF] public void the_constructor_comes_first_then_the_finalizer_and_the_static_one_and_then_the_class() =>
         Fnames.Take(4).Must().SequenceEqual(
            ["Shop.Purchasing.Basket()", "~Shop.Purchasing.Basket()", "static Shop.Purchasing.Basket()", "Shop.Purchasing.Basket"]);
      [XF] public void the_references_are_written_as_they_link() =>
         References.Take(4).Must().SequenceEqual(["Basket()", "~Basket()", "static Basket()", "Purchasing.Basket"]);
      [XF] public async Task each_of_them_links() => await _result.Hits.MustLinkIn(_context);
   }

   public class for_interfaces_before_typing_anything(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "", includesKind: it => it is LinkKind.Symbol.Type.Interface)
   {
      [XF] public void only_interfaces_are_found() => Fnames.Must().SequenceEqual(["Shop.Pricing.IPriceList"]);
      [XF] public void the_total_counts_only_interfaces() => _result.TotalCount.Must().Be(1);
   }

   public class for_namespaces_before_typing_anything(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "", includesKind: it => it is LinkKind.Namespace)
   {
      [XF] public void only_namespaces_are_found() =>
         Fnames.Must().ContainExactlyInAnyOrder(["Shop", "Shop.Sales", "Shop.Purchasing", "Shop.Pricing", "Shop.Pricing.Campaigns"]);
   }

   public class for_two_kinds_of_records(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "Offer", includesKind: it => it is LinkKind.Symbol.Type.RecordClass or LinkKind.Symbol.Type.RecordStruct)
   {
      [XF] public void the_class_with_the_same_fname_is_left_out() =>
         _result.Hits.Select(it => it.Kind).Must().ContainExactlyInAnyOrder(
            [new LinkKind.Symbol.Type.RecordClass(), new LinkKind.Symbol.Type.RecordStruct()]);
   }

   public class for_one_property_when_methods_match_better(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "Save", maxHits: 1, includesKind: it => it is LinkKind.Symbol.Member.Property)
   {
      [XF] public void the_property_is_found() => Fnames.Must().SequenceEqual(["Shop.Purchasing.Order.IsSaved"]);
   }

   public class for_constructors_before_typing_anything(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "", includesKind: it => it is LinkKind.Symbol.Member.Constructor)
   {
      [XF] public void they_are_found_without_a_parenthesis() => Fnames.Must(it => it.Contains("Shop.Purchasing.Basket()"));
      [XF] public void nothing_else_is_found() => _result.Hits.Must(it => it.All(hit => hit.Kind is LinkKind.Symbol.Member.Constructor));
      [XF] public async Task each_of_them_links() => await _result.Hits.MustLinkIn(_context);
   }

   public class for_members_by_a_class_that_declares_constructors(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "Basket", includesKind: it => it is LinkKind.Symbol.Member)
   {
      [XF] public void the_constructors_and_the_finalizer_are_found_since_the_class_is_not() =>
         Fnames.Take(4).Must().ContainExactlyInAnyOrder(["Shop.Purchasing.Basket()", "static Shop.Purchasing.Basket()", "~Shop.Purchasing.Basket()",
                                                 "Shop.Purchasing.Basket.explicit operator Basket"]);
   }

   public class for_classes_and_constructors_by_a_class_that_declares_constructors(IndexedShop shop)
      : When_searching_the_shop_for_symbols(shop, "Basket", includesKind: it => it is LinkKind.Symbol.Type.Class or LinkKind.Symbol.Member.Constructor)
   {
      [XF] public void only_the_class_is_found_until_a_parenthesis_is_typed() => Fnames.Must().SequenceEqual(["Shop.Purchasing.Basket"]);
   }

   public class before_typing_anything(IndexedShop shop) : When_searching_the_shop_for_symbols(shop, "", maxHits: 1000)
   {
      [XF] public void everything_but_constructors_and_finalizers_is_found() =>
         _result.Hits.Must(it => it.Count == _result.TotalCount && it.Count > 40 && !it.Any(hit => hit.Fname!.EndsWith("()", StringComparison.Ordinal)));
      [XF] public async Task each_reference_links_to_the_places_of_its_hit() => await _result.Hits.MustLinkIn(_context);
   }
}
