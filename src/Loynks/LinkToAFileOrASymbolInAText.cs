namespace Loynks;

/// <summary>A link found in a text: the stretch of the text it covers, and what it names.</summary>
/// <param name="Start">Where the stretch starts in the text, counted in characters from 0.</param>
/// <param name="Length">How many characters the stretch covers.</param>
/// <param name="Link">What the stretch names.</param>
public sealed record LinkToAFileOrASymbolInAText(int Start, int Length, LinkToAFileOrASymbol Link);
