namespace Loynks;

/// <summary>One place a link can open at the time it was resolved.</summary>
/// <param name="FilePath">Absolute path to the file.</param>
/// <param name="Position">Where to navigate, or <see langword="null"/> to open the file as a whole.</param>
/// <param name="Declaration">
/// Qualified C# signature for distinguishing matches in a picker, or <see langword="null"/> for a file reference.
/// </param>
public sealed record Destination(string FilePath, FilePosition? Position, string? Declaration);

/// <summary>A point or range of lines in a file. Lines and columns count from one.</summary>
/// <param name="Line">The line to open.</param>
/// <param name="Column">Column on the first line, when specified.</param>
/// <param name="LastLine">Inclusive end of a range, when specified.</param>
public readonly record struct FilePosition(int Line, int? Column = null, int? LastLine = null);
