using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public abstract partial class When_linking_text_in_the_shop
{
   static readonly Destination SavePurchase = new(new LinkKind.Symbol.Member.Method(),
      IndexedShop.File("Shop.Purchasing/Purchases.cs"), new FilePosition(7, 16), "Shop.Purchasing.Order.Save()");
   static readonly Destination SaveSale = new(new LinkKind.Symbol.Member.Method(),
      IndexedShop.File("Shop.Sales/Orders.cs"), new FilePosition(9, 19), "Shop.Sales.Order.Save()");
   static readonly Destination SaveSaleWithReason = new(new LinkKind.Symbol.Member.Method(),
      IndexedShop.File("Shop.Sales/Orders.cs"), new FilePosition(10, 19), "Shop.Sales.Order.Save(string reason)");

   public class a_method_sname(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Save")
   {
      [XF] public void method_is_the_only_link_kind() =>
         OnlyLink.Kinds.Single().Must().BeExactType<LinkKind.Symbol.Member.Method>();
      [XF] public void the_picker_can_distinguish_the_two_classes_and_both_overloads() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder([SavePurchase, SaveSale, SaveSaleWithReason]);
   }

   public class a_method_on_two_classes_with_the_same_sname(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Call Order.Save().")
   {
      [XF] public void the_class_and_method_link_together() => OnlyLink.Text.Must().Be("Order.Save");
      [XF] public void the_clickable_range_ends_before_the_parentheses() => _spans.Single().Range.Must().Be(5..15);
      [XF] public void the_link_offers_all_three_methods() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder([SavePurchase, SaveSale, SaveSaleWithReason]);
      [XF] public void a_qualifier_cannot_start_part_way_through_a_class_sname() =>
         _context.Resolve("der.Save").Must().BeEmpty();
   }

   public class an_overloaded_method_fname(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Shop.Sales.Order.Save")
   {
      [XF] public void the_entire_fname_links() => OnlyLink.Text.Must().Be("Shop.Sales.Order.Save");
      [XF] public void both_overloads_have_their_own_signature_and_position() =>
         OnlyLink.Resolve().Must().ContainExactlyInAnyOrder([SaveSale, SaveSaleWithReason]);
      [XF] public void a_text_only_control_gets_the_same_overloads() =>
         _context.Resolve(OnlyLink.Text).Must().ContainExactlyInAnyOrder([SaveSale, SaveSaleWithReason]);
   }

   public class a_property_on_only_one_of_the_orders(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Order.Status")
   {
      [XF] public void the_class_and_property_link_together() => OnlyLink.Text.Must().Be("Order.Status");
      [XF] public void it_is_a_property_link() => OnlyLink.Kinds.Single().Must().BeExactType<LinkKind.Symbol.Member.Property>();
      [XF] public void it_opens_the_sales_property_at_its_identifier() =>
         OnlyLink.Resolve().Single().Must().Be(new Destination(new LinkKind.Symbol.Member.Property(),
            IndexedShop.File("Shop.Sales/Orders.cs"), new FilePosition(7, 21), "Shop.Sales.Order.Status"));
   }

   public class a_missing_member(IndexedShop shop) : When_linking_text_in_the_shop(shop, "Order.Missing")
   {
      [XF] public void only_the_class_links() => OnlyLink.Text.Must().Be("Order");
      [XF] public void both_classes_are_still_offered() =>
         OnlyLink.Resolve().Select(it => it.Declaration).Must().ContainExactlyInAnyOrder(["Shop.Sales.Order", "Shop.Purchasing.Order"]);
   }

   public class a_property_declared_in_an_extension_block(IndexedShop shop)
      : When_linking_text_in_the_shop(shop, "Dispatch.CanShip")
   {
      [XF] public void the_enclosing_static_class_qualifies_the_property() =>
         OnlyLink.Resolve().Single().Declaration.Must().Be("Shop.Sales.Dispatch.CanShip");
   }

   public class words_that_are_not_member_references(IndexedShop shop) : When_linking_text_in_the_shop(shop, "save STATUS reason get set")
   {
      [XF] public void case_mismatches_parameters_and_accessors_do_not_link() => _spans.Must().BeEmpty();
   }
}
