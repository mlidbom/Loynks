namespace Shop.Sales
{
   public sealed class Order
   {
      public sealed class Line;

      public string Status { get; private set; } = "Draft";

      public void Save() => Status = "Saved";
      public void Save(string reason) => Status = $"Saved ({reason})";

      public Guid Id { get; } = Guid.NewGuid();
   }
}
