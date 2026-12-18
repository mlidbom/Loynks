namespace Loynks;

/// <summary>One part of a reference matched in one checkout or folder.</summary>
/// <param name="Range">The matched span in the original message, including any file position.</param>
/// <param name="Root">The checkout or watched folder, or null for a file outside the index.
/// With <see cref="InMemorySourceIndex"/>, a non-local file uses its containing folder.</param>
/// <param name="IsLocal">Whether the destination is inside the current search scope, including nested checkouts.</param>
/// <param name="Destinations">All matching files and declarations for this span and root.</param>
public sealed record ReferenceMatch(Range Range, string? Root, bool IsLocal, IReadOnlyList<Destination> Destinations);
