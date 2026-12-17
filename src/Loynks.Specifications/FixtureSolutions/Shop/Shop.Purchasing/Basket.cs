using System.Diagnostics;

namespace Shop.Purchasing;

sealed class Basket(int capacity)
{
   public int Capacity { get; } = capacity;

   public Basket() : this(10) {}
   static Basket() => Trace.WriteLine("Basket loaded");
   ~Basket() => Interlocked.Increment(ref _collected);
   static int _collected;
   public static int Collected => Volatile.Read(ref _collected);

   public int this[int index] => index % Capacity;
   public int this[int row, int column] => row * Capacity + column;

   public static Basket operator +(Basket left, Basket right) => new(left.Capacity + right.Capacity);
   public static Basket operator +(Basket basket, int extra) => new(basket.Capacity + extra);
   public static implicit operator int(Basket basket) => basket.Capacity;
   public static explicit operator Basket(int size) => new(size);
   public static Basket operator /(Basket basket, int divisor) => new(basket.Capacity / divisor);
}
