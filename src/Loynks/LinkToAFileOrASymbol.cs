namespace Loynks;

/// <summary>
/// What a link found in a text names, as the text wrote it: a file (<see cref="ToAFile"/>), a C# type or member
/// (<see cref="ToASymbol"/>), or a C# namespace (<see cref="ToANamespace"/>).<br/>
/// Where it leads is asked as it is clicked (<see cref="IWhatLinksInADirectory.WhereItLeads"/>).
/// </summary>
/// <remarks>wip: a sketch of the public API. Its members are not implemented yet.</remarks>
public abstract record LinkToAFileOrASymbol
{
   /// <summary>The link as text, which the GUI keeps in the text it draws and gives back as the link is clicked.</summary>
#pragma warning disable CA1065 // wip: it throws only until it is implemented.
   public string AsText => throw new NotImplementedException();
#pragma warning restore CA1065

   /// <summary>The link that <paramref name="text"/> is, as <see cref="AsText"/> wrote it: null when it is no such link.</summary>
   public static LinkToAFileOrASymbol? FromText(string text) => throw new NotImplementedException();

   /// <summary>A link to the file, or the files, that <paramref name="Path"/> names, at <paramref name="Place"/> in it.</summary>
   /// <param name="Path">The path as the text writes it.</param>
   /// <param name="Place">The place in the file that the text after the path names: null when nothing does.</param>
   public sealed record ToAFile(string Path, PlaceInAFile? Place) : LinkToAFileOrASymbol;

   /// <summary>A link to the declarations of the C# type or member that <paramref name="Name"/> names.</summary>
   /// <param name="Name">As the text writes it: a type's or a member's sname, alone or after those of the types and namespaces it is in.</param>
   public sealed record ToASymbol(string Name) : LinkToAFileOrASymbol;

   /// <summary>A link to the C# namespace that <paramref name="Name"/> names, which leads to the types in it.</summary>
   /// <param name="Name">The namespace as the text writes it: all of it, or its end.</param>
   public sealed record ToANamespace(string Name) : LinkToAFileOrASymbol;
}
