namespace Loynks;

/// <summary>The files and C# symbols of the folders it is given, kept current, and the links to them in a text.</summary>
/// <remarks>wip: a sketch of the public API. Its members are not implemented yet.</remarks>
public sealed class FilesAndSymbolsOfTheFolders : IDisposable
{
   /// <param name="configuration">The folders it covers.</param>
   public FilesAndSymbolsOfTheFolders(LoynksConfiguration configuration) => throw new NotImplementedException();

   /// <summary>What links in texts written in <paramref name="directory"/>: what is under it, the repositories nested in it included.</summary>
   public IWhatLinksInADirectory WhatLinksIn(DirectoryInfo directory) => throw new NotImplementedException();

#pragma warning disable CA1065 // wip: it throws only until it is implemented.
   public void Dispose() => throw new NotImplementedException();
#pragma warning restore CA1065
}
