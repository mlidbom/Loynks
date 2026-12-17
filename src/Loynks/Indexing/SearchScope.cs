namespace Loynks.Indexing;

/// <summary>Explicit relative paths start at the directory. Shortened references can match anywhere under the root.</summary>
readonly record struct SearchScope(string Directory, string Root)
{
   public bool Contains(string path) => IndexedSources.ContainsPath(Root, path);
}
