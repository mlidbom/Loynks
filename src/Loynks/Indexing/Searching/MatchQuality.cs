namespace Loynks.Indexing.Searching;

/// <summary>How well a name matches a <see cref="SearchText"/>, best first.</summary>
enum MatchQuality
{
   /// <summary>The text is the whole name, without regard to case.</summary>
   Exact,
   /// <summary>The name starts with the text.</summary>
   Start,
   /// <summary>Only the starts of its words match, or a level between the names of the text is missing.</summary>
   WordStarts
}
