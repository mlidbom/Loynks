namespace Loynks;

/// <summary>
/// What links in the texts written in one directory: the files and C# symbols under it, those of the repositories nested
/// in it included. <see cref="FilesAndSymbolsOfTheFolders.WhatLinksIn"/> gives it.
/// </summary>
public interface IWhatLinksInADirectory
{
   /// <summary>Every reference in <paramref name="text"/> to a file or a C# symbol: where it is in the text, and its link.</summary>
   IReadOnlyList<LinkToAFileOrASymbolInAText> LinksIn(string text);

   /// <summary>
   /// Where <paramref name="link"/> leads now: nowhere, to one place, or to several when it matches several things.<br/>
   /// Asked as the link is clicked.
   /// </summary>
   IReadOnlyList<PlaceALinkLeadsTo> WhereItLeads(LinkToAFileOrASymbol link);

   /// <summary>Raised when what links here has changed, so a text drawn before may link differently now.</summary>
   event Action Changed;
}
