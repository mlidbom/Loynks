using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop(IndexedShop shop, string text) : IAsyncLifetime
{
   readonly ILinkContext _context = shop.Context;
   readonly string _text = text;
   IReadOnlyList<LinkSpan> _spans = null!;
   ILink OnlyLink => _spans.Single().Link;

   public async ValueTask InitializeAsync() => _spans = await _context.LocalLinksInAsync(_text);
   public ValueTask DisposeAsync() => ValueTask.CompletedTask;

   public class a_file_in_prose(IndexedShop shop) : When_linking_text_in_the_shop(shop, "🛒 See `pUrChAsEs.cs`.")
   {
      [XF] public void only_the_filename_is_clickable() => _spans.Single().Range.Must().Be(8..20);
      [XF] public void the_link_keeps_the_original_case() => OnlyLink.Text.Must().Be("pUrChAsEs.cs");
      [XF] public void it_is_a_file_link() => OnlyLink.Kinds.Single().Must().BeExactType<LinkKind.File>();
      [XF] public void it_opens_the_file_as_a_whole() =>
         OnlyLink.Resolve().Single().Must().Be(
            new Destination(new LinkKind.File(), IndexedShop.File("Shop.Purchasing/Purchases.cs"), null, null));
   }

   public class a_filename_shared_by_two_files(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Terms.md")
   {
      [XF] public void the_link_offers_both_files() =>
         OnlyLink.Resolve().Select(it => it.FilePath).Must().ContainExactlyInAnyOrder(
            [IndexedShop.File("Shop.Purchasing/Terms.md"), IndexedShop.File("Shop.Sales/Terms.md")]);
   }

   public class a_relative_path(IndexedShop shop) : When_linking_text_in_the_shop(shop, "See Shop.Sales/Terms.md.")
   {
      [XF] public void the_path_links_as_one() => OnlyLink.Text.Must().Be("Shop.Sales/Terms.md");
      [XF] public void only_the_sales_terms_match() =>
         OnlyLink.Resolve().Single().FilePath.Must().Be(IndexedShop.File("Shop.Sales/Terms.md"));
   }

   public class a_class_sname_shared_by_two_classes(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Order")
   {
      [XF] public void the_link_has_one_kind() => OnlyLink.Kinds.Single().Must().BeExactType<LinkKind.Symbol.Type.Class>();
      [XF] public void both_declarations_are_offered_at_their_identifiers() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder(
         [
            new Destination(new LinkKind.Symbol.Type.Class(), IndexedShop.File("Shop.Purchasing/Purchases.cs"),
                            new FilePosition(3, 21), "Shop.Purchasing.Order"),
            new Destination(new LinkKind.Symbol.Type.Class(), IndexedShop.File("Shop.Sales/Orders.cs"),
                            new FilePosition(3, 24), "Shop.Sales.Order")
         ]);
      [XF] public void resolving_the_original_text_gives_the_same_choices() =>
         _context.Resolve(OnlyLink.Text).Must().ContainExactlyInAnyOrder(OnlyLink.Resolve());
   }

   public class a_class_fname(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Use Shop.Purchasing.Order.")
   {
      [XF] public void the_entire_fname_links() => OnlyLink.Text.Must().Be("Shop.Purchasing.Order");
      [XF] public void the_class_is_found_even_though_its_file_has_a_different_stem() =>
         OnlyLink.Resolve().Single().FilePath.Must().Be(IndexedShop.File("Shop.Purchasing/Purchases.cs"));
   }

   public class a_nested_class(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Order.Line")
   {
      [XF] public void the_qualified_reference_links_as_one() => OnlyLink.Text.Must().Be("Order.Line");
      [XF] public void the_declaration_includes_the_enclosing_class() =>
         OnlyLink.Resolve().Single().Declaration.Must().Be("Shop.Sales.Order.Line");
   }

   public class a_file_and_a_class_with_the_same_spelling(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Line")
   {
      [XF] public void both_kinds_are_known_before_the_click() =>
         OnlyLink.Kinds.Must().ContainExactlyInAnyOrder([new LinkKind.File(), new LinkKind.Symbol.Type.Class()]);

      [XF] public void the_click_offers_both_destinations() =>
         OnlyLink.Resolve().Select(it => it.FilePath).Must().ContainExactlyInAnyOrder(
            [IndexedShop.File("Shop.Sales/Line"), IndexedShop.File("Shop.Sales/Orders.cs")]);
   }

   public class the_same_class_in_three_conditional_branches(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Receipt")
   {
      [XF] public void all_three_branches_link_regardless_of_the_build_configuration() =>
         OnlyLink.Resolve().Select(it => it.Position!.Value.Line).Must().ContainExactlyInAnyOrder([4, 6, 8]);
   }

   public class an_unmatched_chain_followed_by_a_repeated_word(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "When.Order, When")
   {
      [XF] public void each_matching_word_links_in_display_order() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["When", "Order", "When"]);
      [XF] public void the_link_spans_exclude_punctuation() =>
         _spans.Select(it => it.Range).Must().SequenceEqual([0..4, 5..10, 12..16]);
      [XF] public void resolving_the_chain_as_one_reference_does_not_split_it() =>
         _context.Resolve("When.Order").Must().BeEmpty();
   }

   public class wrong_case_and_longer_words(IndexedShop shop) : When_linking_text_in_the_shop(shop, "order PreOrder ORDER")
   {
      [XF] public void none_of_them_link() => _spans.Must().BeEmpty();
   }

   public class a_long_transcript_with_repeated_and_recased_references(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, string.Concat(Enumerable.Repeat(Message, 500)))
   {
      const string Message = "Order order Terms.md:2 terms.md:7\n";

      [XF] public void each_occurrence_has_its_own_range_and_spelling() =>
         _spans.Select(it => _text[it.Range]).Must().SequenceEqual(
            Enumerable.Repeat(new[] { "Order", "Terms.md:2", "terms.md:7" }, 500).SelectMany(it => it));

      [XF] public void a_later_position_does_not_change_the_first_link() =>
         _spans[1].Link.Resolve().Select(it => it.Position).Distinct().Single().Must().Be(new FilePosition(2));
   }

   public class the_fixture_and_its_build_outputs(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Shop.slnx Shop.Sales.csproj Shop.Sales.AssemblyInfo.cs Shop.Sales.dll")
   {
      [XF] public void only_the_solution_and_csproj_link_as_files() =>
         _spans.Where(it => it.Link.Kinds.Contains(new LinkKind.File())).Select(it => it.Link.Text)
            .Must().SequenceEqual(["Shop.slnx", "Shop.Sales.csproj"]);

      [XF] public void the_ignored_build_outputs_fall_back_to_the_matching_namespace_words() =>
         _spans.Skip(2).Select(it => it.Link.Text).Must().SequenceEqual(["Shop", "Sales", "Shop", "Sales"]);

      [XF] public void those_words_are_only_namespace_links() =>
         _spans.Skip(2).SelectMany(it => it.Link.Kinds).Distinct().Single().Must().BeExactType<LinkKind.Namespace>();
   }
}
