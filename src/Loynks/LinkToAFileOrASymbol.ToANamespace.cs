namespace Loynks;

public abstract partial record LinkToAFileOrASymbol
{
   /// <summary>A link to the C# namespace that <paramref name="Name"/> names, which leads to the types in it.</summary>
   /// <param name="Name">The namespace as the text writes it: all of it, or its end.</param>
   public sealed record ToANamespace(string Name) : LinkToAFileOrASymbol;
}
