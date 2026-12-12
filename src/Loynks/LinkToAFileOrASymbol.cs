namespace Loynks;

/// <summary>
/// What a link found in a text names, as the text wrote it: a file (<see cref="ToAFile"/>), a C# type or member
/// (<see cref="ToASymbol"/>), or a C# namespace (<see cref="ToANamespace"/>).<br/>
/// Where it leads is asked as it is clicked (<see cref="IWhatLinksInADirectory.WhereItLeads"/>).
/// </summary>
/// <remarks>wip: a sketch of the public API. Its members are not implemented yet.</remarks>
public abstract partial record LinkToAFileOrASymbol
{
   /// <summary>The link as text, which the GUI keeps in the text it draws and gives back as the link is clicked.</summary>
#pragma warning disable CA1065 // wip: it throws only until it is implemented.
   public string AsText => throw new NotImplementedException();
#pragma warning restore CA1065

   /// <summary>The link that <paramref name="text"/> is, as <see cref="AsText"/> wrote it: null when it is no such link.</summary>
   public static LinkToAFileOrASymbol? FromText(string text) => throw new NotImplementedException();
}
