using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   public class members_of_purchase_orders(IndexedShop shop) : When_linking_text_in_the_shop(shop,
      "Shop.Purchasing.Order.Id SupplierId MinLines Order.MaxLines OrderState.Paid Order.Saved SavedToStore")
   {
      [XF] public void the_first_field() => Check(0..24, "Order.Id", new LinkKind.Symbol.Member.Field(), 13, 27);
      [XF] public void the_second_field_in_the_same_declaration() => Check(25..35, "Order.SupplierId", new LinkKind.Symbol.Member.Field(), 13, 48);
      [XF] public void the_first_constant() => Check(36..44, "Order.MinLines", new LinkKind.Symbol.Member.Constant(), 14, 21);
      [XF] public void the_second_constant_in_the_same_declaration() => Check(45..59, "Order.MaxLines", new LinkKind.Symbol.Member.Constant(), 14, 35);
      [XF] public void the_enum_member() => Check(60..75, "OrderState.Paid", new LinkKind.Symbol.Member.EnumMember(), 25, 33);
      [XF] public void the_field_like_event() => Check(76..87, "Order.Saved", new LinkKind.Symbol.Member.Event(), 16, 31);
      [XF] public void the_event_with_explicit_accessors() => Check(88..100, "Order.SavedToStore", new LinkKind.Symbol.Member.Event(), 18, 30);

      [XF] public void the_enum_nested_in_a_record_qualifies_its_members() =>
         _context.Resolve("Price.Currency.Euro").Single().Declaration.Must().Be("Shop.Pricing.Price.Currency.Euro");

      [XF] public void event_accessors_are_not_separate_declarations() =>
         _context.Resolve("Order.SavedToStore.add").Must().BeEmpty();

      void Check(Range range, string member, LinkKind kind, int line, int column)
      {
         var link = _spans.Single(it => it.Range.Equals(range)).Link;
         var destination = new Destination(kind, IndexedShop.File("Shop.Purchasing/Purchases.cs"),
                                           new FilePosition(line, column), "Shop.Purchasing." + member);
         (link.Text, link.Kinds.Single(), link.Resolve().Single()).Must().Be((_text[range], kind, destination));
      }
   }

   public class a_field_and_a_property_with_the_same_spelling(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Order.Id")
   {
      [XF] public void the_qualified_reference_links_as_one() => OnlyLink.Text.Must().Be("Order.Id");
      [XF] public void the_view_sees_both_kinds() =>
         OnlyLink.Kinds.Must().ContainExactlyInAnyOrder([new LinkKind.Symbol.Member.Field(), new LinkKind.Symbol.Member.Property()]);

      [XF] public void the_picker_offers_both_declarations() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder(
         [
            new Destination(new LinkKind.Symbol.Member.Field(), IndexedShop.File("Shop.Purchasing/Purchases.cs"),
                            new FilePosition(13, 27), "Shop.Purchasing.Order.Id"),
            new Destination(new LinkKind.Symbol.Member.Property(), IndexedShop.File("Shop.Sales/Orders.cs"),
                            new FilePosition(12, 19), "Shop.Sales.Order.Id")
         ]);

      [XF] public void the_bare_sname_offers_the_same_destinations() =>
         _context.Resolve("Id").Must().ContainExactlyInAnyOrder(OnlyLink.Resolve());
   }
}
