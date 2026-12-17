namespace Shop.Purchasing;

public sealed class Order
{
   public bool IsSaved { get; private set; }

   public void Save() => IsSaved = true;
}
