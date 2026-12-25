namespace Loynks.Indexing.Searching;

/// <summary>How well a file or symbol matches a <see cref="SearchText"/>, best first.</summary>
enum MatchQuality
{
   /// <summary>The text is the whole name, without regard to case.</summary>
   WholeName,
   /// <summary>The name starts with the text.</summary>
   StartOfName,
   /// <summary>The name contains the text as it was typed.</summary>
   InName,
   /// <summary>The text matches the starts of words in the name.</summary>
   WordsInName,
   /// <summary>The text only matches the qualifier and the name together.</summary>
   QualifierAndName,
   /// <summary>The text matches the qualifier alone.</summary>
   Qualifier
}
