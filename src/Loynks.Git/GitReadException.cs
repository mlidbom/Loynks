namespace Loynks.Git;

/// <summary>Git could not determine which paths belong in the index.</summary>
internal sealed class GitReadException(string message) : IOException(message);
