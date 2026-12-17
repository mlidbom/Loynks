namespace Shop.Pricing;

interface IPriceList
{
   Quote Find(ProductCode product);
}

public readonly record struct ProductCode(string Value);

public sealed record Price(decimal Amount)
{
   public enum Currency { Euro, Krona }
}

readonly struct Quantity(int units)
{
   public int Units { get; } = units;
}
