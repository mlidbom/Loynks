using Loynks.Indexing;

namespace Loynks;

/// <summary>
/// The rules for which snames in a text don't link, although a symbol or namespace has that sname. Each rule is off by default,
/// and then every sname links.
/// </summary>
/// <remarks>
/// The rules affect the links that <see cref="ILinkContext.FindLinksAsync"/> finds, and only snames that stand alone. Qnames,
/// their parts and files always link, and so does an sname that is also the name of a file.
/// <see cref="ILinkContext.Resolve"/> and searches ignore the rules.<br/>
/// An sname with a digit or an underscore, such as <c>_folder</c>, is no ordinary word and always links.
/// </remarks>
public sealed record SnameFilterConfig
{
   /// <summary>An sname that starts with a lowercase letter only links if it is camelCase: <c>orderId</c> links, <c>once</c> doesn't.</summary>
   public bool RequireCamelCaseForLowercase { get; init; }

   /// <summary>
   /// At the start of a sentence, a capitalized sname only links if it has another capital: <c>OrderLine</c> links, <c>Order</c> doesn't.
   /// </summary>
   /// <remarks>
   /// A sentence starts after a period, question mark or exclamation mark and a space, on the same line. The start of a line,
   /// a list item such as <c>1. Order</c> and the text after a colon don't count.
   /// </remarks>
   public bool RequirePascalCaseAtSentenceStart { get; init; }

   internal bool Excludes(WordInText word)
   {
      return (IsExcludedAsLowercase() || IsExcludedAtSentenceStart()) && !word.IsPartOfDottedChain;

      bool IsExcludedAsLowercase() => RequireCamelCaseForLowercase && word.IsLowercase;
      bool IsExcludedAtSentenceStart() => RequirePascalCaseAtSentenceStart && word.IsCapitalized && word.IsAtSentenceStart;
   }
}
