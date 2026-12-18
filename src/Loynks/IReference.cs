namespace Loynks;

/// <summary>
/// One occurrence in a message. The longest match across the watched folders determines the
/// underline. Individual checkouts can match different parts of that same text.
/// </summary>
public interface IReference
{
   /// <summary>The zero-based, end-exclusive range in the message.</summary>
   Range Range { get; }

   /// <summary>The original spelling at <see cref="IReference.Range"/>.</summary>
   string Text { get; }

   /// <summary>The kinds matching the whole reference at scan time.</summary>
   IReadOnlyList<LinkKind> Kinds { get; }

   /// <summary>
   /// What the current context would link on its own, in message order. This can be the
   /// whole reference, several smaller links or nothing. Includes explicit paths and their siblings.
   /// All ranges refer to the original message.
   /// </summary>
   IReadOnlyList<LinkSpan> LocalLinks { get; }

   /// <summary>
   /// Resolves this text again against the current in-memory index. Returns each checkout's
   /// matches, including local ones. A whole match in one checkout does not hide partial
   /// matches in another. No wait for indexing or disk access.
   /// </summary>
   IReadOnlyList<ReferenceMatch> ResolveAll();
}
