using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   static readonly string Pricing = IndexedShop.File("Shop.Purchasing/Pricing.cs");
   static readonly string Quotes = IndexedShop.File("Shop.Purchasing/Quotes.cs");

   public class pricing_types(IndexedShop shop) : When_linking_text_in_the_shop(shop,
      "IPriceList Price ProductCode Quantity Price.Currency Unavailable Quote QuoteFor")
   {
      [XF] public void an_interface() => Check(0..10, "IPriceList", new LinkKind.Symbol.Type.Interface(), Pricing, 3, 11);
      [XF] public void a_record() => Check(11..16, "Price", new LinkKind.Symbol.Type.RecordClass(), Pricing, 10, 22);
      [XF] public void a_record_struct() => Check(17..28, "ProductCode", new LinkKind.Symbol.Type.RecordStruct(), Pricing, 8, 31);
      [XF] public void a_struct() => Check(29..37, "Quantity", new LinkKind.Symbol.Type.Struct(), Pricing, 15, 17);
      [XF] public void a_nested_enum() => Check(38..52, "Price.Currency", new LinkKind.Symbol.Type.Enum(), Pricing, 12, 16);
      [XF] public void an_explicit_record_class() => Check(53..64, "Unavailable", new LinkKind.Symbol.Type.RecordClass(), Quotes, 3, 31);
      [XF] public void a_union() => Check(65..70, "Quote", new LinkKind.Symbol.Type.Union(), Quotes, 5, 10);
      [XF] public void a_delegate() => Check(71..79, "QuoteFor", new LinkKind.Symbol.Type.Delegate(), Quotes, 7, 19);

      [XF] public void an_interface_still_qualifies_its_methods() =>
         _context.Resolve("IPriceList.Find").Single().Declaration.Must().Be("Shop.Pricing.IPriceList.Find(ProductCode product)");

      [XF] public void a_struct_still_qualifies_its_properties() =>
         _context.Resolve("Quantity.Units").Single().Declaration.Must().Be("Shop.Pricing.Quantity.Units");

      [XF] public void type_references_are_case_sensitive() => _context.Resolve("productCode").Must().BeEmpty();

      void Check(Range range, string text, LinkKind kind, string file, int line, int column)
      {
         var span = _spans.Single(it => it.Link.Text == text);
         var destination = new Destination(kind, file, new FilePosition(line, column), "Shop.Pricing." + text);
         (span.Range, span.Link.Kinds.Single(), span.Link.Resolve().Single()).Must().Be((range, kind, destination));
      }
   }

   public class a_namespace_declared_in_two_files(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "See Shop.Pricing.")
   {
      [XF] public void the_whole_namespace_links() => _spans.Single().Range.Must().Be(4..16);
      [XF] public void both_declarations_give_one_namespace_icon() =>
         OnlyLink.Kinds.Single().Must().BeExactType<LinkKind.Namespace>();

      [XF] public void the_file_scoped_and_block_scoped_declarations_both_open_at_pricing() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder(
         [
            new Destination(new LinkKind.Namespace(), Pricing, new FilePosition(1, 16), "Shop.Pricing"),
            new Destination(new LinkKind.Namespace(), Quotes, new FilePosition(1, 16), "Shop.Pricing")
         ]);

      [XF] public void the_namespace_sname_also_offers_both_declarations() =>
         _context.Resolve("Pricing").Must().ContainExactlyInAnyOrder(OnlyLink.Resolve());

      [XF] public void the_outer_namespace_has_its_own_position() =>
         _context.Resolve("Shop").Single(it => it.FilePath == Pricing).Must().Be(
            new Destination(new LinkKind.Namespace(), Pricing, new FilePosition(1, 11), "Shop"));
   }

   public class a_nested_namespace(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Pricing.Campaigns")
   {
      [XF] public void the_qualified_suffix_links_as_one() => OnlyLink.Text.Must().Be("Pricing.Campaigns");
      [XF] public void the_destination_includes_the_outer_namespace() =>
         OnlyLink.Resolve().Single().Must().Be(
            new Destination(new LinkKind.Namespace(), Quotes, new FilePosition(9, 14), "Shop.Pricing.Campaigns"));
   }

   public class a_type_with_a_different_kind_in_each_branch(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Shop.Pricing.Campaigns.Offer")
   {
      const string Offer = "Shop.Pricing.Campaigns.Offer";

      [XF] public void one_link_has_all_three_kinds() =>
         OnlyLink.Kinds.Must().ContainExactlyInAnyOrder(
            [new LinkKind.Symbol.Type.RecordClass(), new LinkKind.Symbol.Type.RecordStruct(), new LinkKind.Symbol.Type.Class()]);

      [XF] public void each_branch_keeps_its_physical_position_and_kind() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder(
         [
            new Destination(new LinkKind.Symbol.Type.RecordClass(), Quotes, new FilePosition(12, 28), Offer),
            new Destination(new LinkKind.Symbol.Type.RecordStruct(), Quotes, new FilePosition(14, 37), Offer),
            new Destination(new LinkKind.Symbol.Type.Class(), Quotes, new FilePosition(16, 27), Offer)
         ]);
   }
}
