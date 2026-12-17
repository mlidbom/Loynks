using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   public class two_methods_joined_by_a_slash(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Save/Find")
   {
      [XF] public void both_methods_link_without_the_slash() => _spans.Select(it => it.Range).Must().SequenceEqual([0..4, 5..9]);

      [XF] public void all_overloads_are_still_available() =>
         _spans.First().Link.Resolve().Must().ContainExactlyInAnyOrder(_context.Resolve("Save"));
   }

   public class only_one_word_matches(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "missing/Order.Save and Find/unknown")
   {
      [XF] public void the_other_word_is_independent() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["Order.Save", "Find"]);
   }

   public class a_path_and_a_web_address(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Shop.Sales/Line https://example.org/Save/Find?sort=Order")
   {
      [XF] public void the_real_path_stays_whole_and_the_url_is_left_to_the_view() => OnlyLink.Text.Must().Be("Shop.Sales/Line");
      [XF] public void the_path_leads_only_to_the_file() => OnlyLink.Kinds.Single().Must().BeExactType<LinkKind.File>();
   }

   public class a_missing_path(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, @"wrong/Manual/Basics.md C:\missing\Save\Find ./Order/Save")
   {
      [XF] public void a_failed_path_cannot_turn_into_a_different_file() => _spans.Must().BeEmpty();
   }

   public class an_unknown_qualifier_before_a_method(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "When.Missing.Purchasing.Order.Save")
   {
      [XF] public void earlier_words_still_link_and_the_longest_suffix_stays_whole() =>
         _spans.Select(it => _text[it.Range]).Must().SequenceEqual(["When", "Purchasing.Order.Save"]);

      [XF] public void the_extra_qualifier_excludes_the_sales_overloads() =>
         _spans.Last().Link.Resolve().Single().Declaration.Must().Be("Shop.Purchasing.Order.Save()");
   }

   public class a_failed_chain_with_an_ambiguous_suffix(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "X.Y.Order.Save")
   {
      [XF] public void none_of_the_matching_overloads_is_lost() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder(_context.Resolve("Order.Save"));

      [XF] public void a_whole_reference_lookup_does_not_drop_the_failed_prefix() =>
         _context.Resolve(_text).Must().BeEmpty();
   }

   public class an_unknown_prefix_on_a_namespace(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Unknown.Pricing.Campaigns")
   {
      [XF] public void the_namespace_suffix_links_as_one() => OnlyLink.Text.Must().Be("Pricing.Campaigns");
   }

   public class an_incomplete_qualifier(IndexedShop shop) : When_linking_text_in_the_shop(shop, "X.PreOrder.Save")
   {
      [XF] public void a_suffix_cannot_start_inside_a_word() => OnlyLink.Text.Must().Be("Save");
   }
}
