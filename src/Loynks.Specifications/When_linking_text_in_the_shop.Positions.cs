using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   public class a_line_number(IndexedShop shop) : When_linking_text_in_the_shop(shop, "See Purchases.cs:7.")
   {
      [XF] public void the_number_is_part_of_the_clickable_text() => OnlyLink.Text.Must().Be("Purchases.cs:7");
      [XF] public void the_column_is_unspecified() => At(new FilePosition(7));
   }

   public class a_line_and_column(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Purchases.cs:7:16")
   {
      [XF] public void both_numbers_belong_to_the_link() => OnlyLink.Text.Must().Be("Purchases.cs:7:16");
      [XF] public void the_position_counts_from_one() => At(new FilePosition(7, 16));
   }

   public class a_range_in_a_path_with_spaces(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Read 'Shop Docs/Return Policy.md#L7-L10'.")
   {
      [XF] public void the_range_is_inside_the_link_and_the_quotes_are_outside() =>
         OnlyLink.Text.Must().Be(Policy + "#L7-L10");

      [XF] public void the_last_line_is_inclusive() => At(new FilePosition(7, LastLine: 10));
   }

   public class a_compiler_message(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, $"{IndexedShop.File(Policy)}(7,16): error CS1002")
   {
      [XF] public void the_drive_and_parentheses_belong_to_the_link() =>
         OnlyLink.Text.Must().Be(IndexedShop.File(Policy) + "(7,16)");

      [XF] public void the_drive_colon_is_preserved() => At(new FilePosition(7, 16));
   }

   public class an_ambiguous_filename_with_a_position(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Terms.md:1:2")
   {
      [XF] public void both_files_get_the_requested_position() =>
         OnlyLink.Resolve().Select(it => it.Position).Must().SequenceEqual([new FilePosition(1, 2), new FilePosition(1, 2)]);

      [XF] public void both_destinations_round_trip() => At(new FilePosition(1, 2));
   }

   public class invalid_positions(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Terms.md:0 Terms.md(1,0) Terms.md#L10-L1 Terms.md:999999999999")
   {
      [XF] public void only_the_filenames_link() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["Terms.md", "Terms.md", "Terms.md", "Terms.md"]);
   }

   public class a_line_number_after_a_symbol(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Order:42")
   {
      [XF] public void a_number_in_prose_does_not_override_a_declaration_position() => OnlyLink.Text.Must().Be("Order");
   }

   public class a_single_line_fragment(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "See Shop Docs/Return Policy.md#L42.")
   {
      [XF] public void the_fragment_belongs_to_the_link() => OnlyLink.Text.Must().Be(Policy + "#L42");
      [XF] public void the_line_has_no_end_or_column() => At(new FilePosition(42));
   }

   public class a_colon_range_on_a_partial_path(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Read Manual/Basics.md:63-71, please.")
   {
      [XF] public void the_end_is_clickable() => OnlyLink.Text.Must().Be("Manual/Basics.md:63-71");
      [XF] public void both_files_get_the_inclusive_range()
      {
         OnlyLink.Resolve().Count.Must().Be(2);
         At(new FilePosition(63, LastLine: 71));
      }
   }

   public class invalid_ranges(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Terms.md:9-7 Terms.md#L0 Terms.md:7-0 Terms.md#L3-L999999999999")
   {
      [XF] public void no_partial_position_survives() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["Terms.md", "Terms.md", "Terms.md", "Terms.md"]);
   }

   void At(FilePosition position)
   {
      var destinations = OnlyLink.Resolve();
      destinations.Select(it => it.Position).Distinct().Single().Must().Be(position);
      _context.Resolve(OnlyLink.Text).Must().ContainExactlyInAnyOrder(destinations);
   }
}
