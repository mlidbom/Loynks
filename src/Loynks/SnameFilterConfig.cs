using Loynks.Indexing;

namespace Loynks;

/// <summary>
/// The rules for which snames in a text don't link, although a symbol, a namespace or a file has that sname. Each rule is off by
/// default, and then every sname links.
/// </summary>
/// <remarks>
/// The rules affect the links that <see cref="ILinkContext.FindLinksAsync"/> finds. All except <see cref="ExcludeSingleWordFiles"/>
/// affect only snames that stand alone. Qnames always link, and so does a path or a filename with an extension.
/// <see cref="ILinkContext.Resolve"/> and searches ignore the rules.<br/>
/// An sname with a digit or an underscore, such as <c>_folder</c>, is no ordinary word and always links.
/// </remarks>
public sealed record SnameFilterConfig
{
   /// <summary>An sname that starts with a lowercase letter only links if it is camelCase: <c>orderId</c> links, <c>once</c> doesn't.</summary>
   /// <remarks>Doesn't affect an sname that links to a file. <see cref="ExcludeSingleWordFiles"/> does.</remarks>
   public bool RequireCamelCaseForLowercase { get; init; }

   /// <summary>
   /// At the start of a sentence, a capitalized sname only links if it has another capital: <c>OrderLine</c> links, <c>Order</c> doesn't.
   /// </summary>
   /// <remarks>
   /// A sentence starts after a period, question mark or exclamation mark and a space, on the same line. The start of a line,
   /// a list item such as <c>1. Order</c> and the text after a colon don't count.<br/>
   /// Doesn't affect an sname that links to a file. <see cref="ExcludeSingleWordFiles"/> does.
   /// </remarks>
   public bool RequirePascalCaseAtSentenceStart { get; init; }

   /// <summary>
   /// A single word doesn't link to a file with that name: <c>tools/gradlew</c> links, <c>gradlew</c> doesn't.
   /// </summary>
   /// <remarks>
   /// <c>branch</c>, <c>Return</c> and <c>LICENSE</c> are single words. <c>pre-push</c> and <c>TestUsingWildcards</c> aren't, and
   /// link. So does a word with a file position, such as <c>LICENSE:7</c>. The parts of a longer text that doesn't link as a whole
   /// are words too, such as <c>branch</c> in <c>branch.Missing</c>.<br/>
   /// The word can still link to a symbol or namespace with the same sname, but then no longer leads to the file.
   /// </remarks>
   public bool ExcludeSingleWordFiles { get; init; }

   /// <summary>A shorter word doesn't link, neither to a symbol or namespace nor to a file. By default 1, and then words of every length link.</summary>
   /// <remarks>With 4, <c>Core</c> links, but <c>I</c>, <c>On</c> and <c>API</c> don't.</remarks>
   /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
   public int MinimumWordLength
   {
      get;
      init
      {
         ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
         field = value;
      }
   } = 1;

   internal bool ExcludesFiles(Word word) => ExcludeSingleWordFiles && word.IsSingle;

   /// <param name="occurrence">Where the word stands.</param>
   /// <param name="link">The link that the word there would become.</param>
   internal bool Excludes(WordInText occurrence, ILink link)
   {
      if (occurrence.IsPartOfDottedChain) return false;
      if (IsTooShort()) return true;
      return (IsExcludedAsLowercase() || IsExcludedAtSentenceStart()) && !LeadsToFile();

      bool IsTooShort() => occurrence.Word.Length < MinimumWordLength && occurrence.Word.HasOnlyLetters;
      bool IsExcludedAsLowercase() => RequireCamelCaseForLowercase && occurrence.Word.IsLowercase;
      bool IsExcludedAtSentenceStart() => RequirePascalCaseAtSentenceStart && occurrence.Word.IsCapitalized && occurrence.IsAtSentenceStart;
      bool LeadsToFile() => link.Kinds.Any(it => it is LinkKind.File);
   }
}
