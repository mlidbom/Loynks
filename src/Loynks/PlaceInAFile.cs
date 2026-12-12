namespace Loynks;

/// <summary>
/// A place in a file: the line <see cref="Line"/>, or the lines from it to <see cref="LastLine"/>, and a column.<br/>
/// Counted from 1, as compilers and editors count them.
/// </summary>
public sealed record PlaceInAFile(int Line, int? LastLine, int? Column);
