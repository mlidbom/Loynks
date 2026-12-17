namespace Shop.Purchasing;

public sealed class Order
{
   public bool IsSaved { get; private set; }

   public void Save()
   {
      IsSaved = true;
      Saved?.Invoke(this, EventArgs.Empty);
   }

   internal readonly Guid Id = Guid.NewGuid(), SupplierId = Guid.NewGuid();
   public const int MinLines = 1, MaxLines = 99;

   public event EventHandler? Saved;

   public event EventHandler SavedToStore
   {
      add => Saved += value;
      remove => Saved -= value;
   }
}

public enum OrderState { Draft, Paid }
