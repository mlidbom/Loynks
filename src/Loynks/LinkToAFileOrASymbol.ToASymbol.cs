namespace Loynks;

public abstract partial record LinkToAFileOrASymbol
{
   /// <summary>A link to the declarations of the C# type or member that <paramref name="Name"/> names.</summary>
   /// <param name="Name">As the text writes it: a type's or a member's sname, alone or after those of the types and namespaces it is in.</param>
   public sealed record ToASymbol(string Name) : LinkToAFileOrASymbol;
}
