using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   public class special_members_of_basket(IndexedShop shop) : When_linking_text_in_the_shop(shop,
      "Basket; Basket(); Shop.Purchasing.Basket(...); static Basket(); ~Basket(); Basket.this[...]; " +
      "Basket.operator +; Basket.implicit operator int; explicit operator Basket")
   {
      const string Basket = "Shop.Purchasing.Basket";
      static readonly string File = IndexedShop.File("Shop.Purchasing/Basket.cs");

      [XF] public void each_reference_including_its_distinguishing_punctuation_is_one_link() =>
         _spans.Select(it => it.Range).Must().SequenceEqual(
            [0..6, 8..16, 18..45, 47..62, 64..73, 75..91, 93..110, 112..140, 142..166]);

      [XF] public void a_bare_type_reference_opens_only_the_type() =>
         Check("Basket", new LinkKind.Symbol.Type.Class(), (5, 14, Basket));

      [XF] public void the_primary_and_explicit_constructors_have_separate_signatures() =>
         Check("Basket()", new LinkKind.Symbol.Member.Constructor(), (5, 14, Basket + "(int capacity)"), (9, 11, Basket + "()"));

      [XF] public void the_qualified_ellipsis_form_finds_the_same_constructors() =>
         Link("Shop.Purchasing.Basket(...)").Resolve().Must().ContainExactlyInAnyOrder(Link("Basket()").Resolve());

      [XF] public void the_static_constructor_is_distinct() =>
         Check("static Basket()", new LinkKind.Symbol.Member.StaticConstructor(), (10, 11, "static " + Basket + "()"));

      [XF] public void the_finalizer_opens_at_the_tilde() =>
         Check("~Basket()", new LinkKind.Symbol.Member.Finalizer(), (11, 4, Basket + ".~Basket()"));

      [XF] public void the_indexers_open_at_this_with_distinct_signatures() =>
         Check("Basket.this[...]", new LinkKind.Symbol.Member.Indexer(),
            (15, 15, Basket + ".this[int index]"), (16, 15, Basket + ".this[int row, int column]"));

      [XF] public void both_addition_operators_open_at_the_plus() =>
         Check("Basket.operator +", new LinkKind.Symbol.Member.Operator(),
            (18, 34, Basket + ".operator +(Basket left, Basket right)"),
            (19, 34, Basket + ".operator +(Basket basket, int extra)"));

      [XF] public void the_implicit_conversion_includes_the_target_type() =>
         Check("Basket.implicit operator int", new LinkKind.Symbol.Member.ConversionOperator(),
            (20, 18, Basket + ".implicit operator int(Basket basket)"));

      [XF] public void an_unqualified_explicit_conversion_finds_its_declaring_type() =>
         Check("explicit operator Basket", new LinkKind.Symbol.Member.ConversionOperator(),
            (21, 18, Basket + ".explicit operator Basket(int size)"));

      [XF] public void all_saved_texts_resolve_like_their_links() =>
         _spans.All(it => _context.Resolve(it.Link.Text).SequenceEqual(it.Link.Resolve())).Must().BeTrue();

      [XF] public void the_union_case_list_is_not_a_primary_constructor() =>
         _context.Resolve("Quote()").Must().BeEmpty();

      ILink Link(string text) => _spans.Single(it => it.Link.Text == text).Link;

      void Check(string text, LinkKind kind, params (int Line, int Column, string Signature)[] places)
      {
         var link = Link(text);
         link.Kinds.Single().Must().Be(kind);
         link.Resolve().Must().ContainExactlyInAnyOrder(places.Select(it =>
            new Destination(kind, File, new FilePosition(it.Line, it.Column), it.Signature)));
      }
   }

   public class unqualified_operators_and_indexers(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "operator /, operator+, this[]")
   {
      [XF] public void each_form_preserves_its_spelling() =>
         _spans.Select(it => it.Link.Text).Must().SequenceEqual(["operator /", "operator+", "this[]"]);

      [XF] public void the_division_sign_is_part_of_the_operator() =>
         _spans.First().Link.Resolve().Single().Declaration.Must().Be("Shop.Purchasing.Basket.operator /(Basket basket, int divisor)");

      [XF] public void compact_operator_spelling_still_finds_both_overloads() =>
         _context.Resolve("operator+").Must().ContainExactlyInAnyOrder(_context.Resolve("Basket.operator +"));

      [XF] public void empty_brackets_find_the_same_indexers_as_an_ellipsis() =>
         _context.Resolve("this[]").Must().ContainExactlyInAnyOrder(_context.Resolve("Basket.this[...]"));
   }
}
