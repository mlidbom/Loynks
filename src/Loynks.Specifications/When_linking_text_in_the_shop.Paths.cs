using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   const string Policy = "Shop Docs/Return Policy.md";

   public class a_path_with_spaces_in_a_sentence(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Read Shop Docs/Return Policy.md, please.")
   {
      [XF] public void the_longest_path_wins_over_the_namespace_and_the_two_shorter_files() =>
         OnlyLink.Resolve().Single().FilePath.Must().Be(IndexedShop.File(Policy));

      [XF] public void both_the_prose_and_the_comma_stay_outside() =>
         _spans.Single().Range.Must().Be(5..(5 + Policy.Length));
   }

   public class a_quoted_path_with_backslashes(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Try \"shop docs\\Return policy.MD\".")
   {
      [XF] public void the_text_keeps_its_case_and_separator_without_the_quotes() =>
         OnlyLink.Text.Must().Be(@"shop docs\Return policy.MD");

      [XF] public void the_link_opens_the_longer_file() =>
         OnlyLink.Resolve().Single().FilePath.Must().Be(IndexedShop.File(Policy));
   }

   public class a_full_path_in_backticks(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, $"Read `{IndexedShop.File(Policy)}`.")
   {
      [XF] public void the_backticks_are_outside_the_link() => OnlyLink.Text.Must().Be(IndexedShop.File(Policy));
   }

   public class a_full_path_without_quotes(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, $"Read {IndexedShop.File(Policy)} before closing.")
   {
      [XF] public void the_link_ends_at_the_filename() => OnlyLink.Text.Must().Be(IndexedShop.File(Policy));
   }

   public class two_files_in_prose(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Read Return Policy.md and Policy.md.")
   {
      [XF] public void a_longer_filename_can_link_without_its_folder() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["Return Policy.md", "Policy.md"]);
   }

   public class a_quoted_shorter_path(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "'Shop Docs/Return' Policy.md")
   {
      [XF] public void the_closing_quote_ends_the_first_link() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["Shop Docs/Return", "Policy.md"]);
   }
}
