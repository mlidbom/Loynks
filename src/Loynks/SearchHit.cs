namespace Loynks;

/// <summary>
/// A file or symbol found by its name. One hit has every checkout with that name.
/// Overloads share a hit, and so do the parts of a partial type.
/// </summary>
/// <param name="Reference">
/// What to write in a text to link to it: the qname, or more of the path or namespace when the qname fits something else in
/// the watched folders. For a file whose path within its checkout isn't enough either, a path from the working directory,
/// such as <c>./README.md</c>, or an absolute path. <see cref="ILinkContext.FindLinksAsync"/> links it, except for a path
/// with punctuation that it doesn't read, such as braces or a hyphen between spaces.<br/>
/// A whole fname that other fnames end with, such as <c>Till.Open</c> beside <c>Shop.Till.Open</c>, links to those too.
/// </param>
/// <param name="Kind">What it is. Declarations of different kinds are separate hits.</param>
/// <param name="Fname">
/// The fname of a symbol, or <see langword="null"/> for a file: each checkout has its own <see cref="Destination.FilePath"/>.
/// </param>
/// <param name="Places">
/// The checkouts that have it, local ones first and then by <see cref="SearchHitPlace.Root"/>. The places after the first
/// are duplicates. They have the same name, but the contents can differ.
/// </param>
public sealed record SearchHit(string Reference, LinkKind Kind, string? Fname, IReadOnlyList<SearchHitPlace> Places)
{
   /// <summary>Whether the search scope of the <see cref="ILinkContext"/> has it. Otherwise only other checkouts do.</summary>
   public bool IsLocal => Places[0].IsLocal;
}

/// <summary>One checkout or folder with a <see cref="SearchHit"/>.</summary>
/// <param name="Root">The checkout or watched folder.
/// With <see cref="InMemorySourceIndex"/>, a non-local file outside its repositories uses its containing folder.</param>
/// <param name="IsLocal">Whether it is inside the search scope of the <see cref="ILinkContext"/>, including nested checkouts.</param>
/// <param name="Destinations">The file, or all declarations of the symbol. A namespace has one, as when it is resolved.</param>
public sealed record SearchHitPlace(string Root, bool IsLocal, IReadOnlyList<Destination> Destinations);
