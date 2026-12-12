namespace Loynks;

public abstract partial record LinkToAFileOrASymbol
{
   /// <summary>A link to the file, or the files, that <paramref name="Path"/> names, at <paramref name="Place"/> in it.</summary>
   /// <param name="Path">The path as the text writes it.</param>
   /// <param name="Place">The place in the file that the text after the path names: null when nothing does.</param>
   public sealed record ToAFile(string Path, PlaceInAFile? Place) : LinkToAFileOrASymbol;
}
