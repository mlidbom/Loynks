namespace Shop.Sales;

public static class Dispatch
{
   extension(Order order)
   {
      public bool CanShip => order.Status != "Draft";
   }
}
