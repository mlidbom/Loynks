namespace Loynks;

/// <summary>One of the places a link leads to: a file, or where a C# symbol is declared.</summary>
/// <param name="Kind">What a symbol's declaration declares: null for a file.</param>
/// <param name="WhatItIs">A symbol's fname, or a file's path.</param>
/// <param name="File">The file to open.</param>
/// <param name="Place">Where in the file: null for its top.</param>
public sealed record PlaceALinkLeadsTo(KindOfDeclaration? Kind, string WhatItIs, FileInfo File, PlaceInAFile? Place);
