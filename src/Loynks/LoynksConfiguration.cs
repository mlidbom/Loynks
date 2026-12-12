namespace Loynks;

/// <summary>What a <see cref="FilesAndSymbolsOfTheFolders"/> is created with.</summary>
/// <param name="Folders">The folders whose files and C# symbols it finds and keeps current.</param>
public sealed record LoynksConfiguration(IReadOnlyList<DirectoryInfo> Folders);
