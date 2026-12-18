namespace Loynks.Indexing;

/// <summary>Explicit relative paths start at the directory. Shortened references can match anywhere under the root.</summary>
readonly record struct SearchScope(string Directory, string Root, Func<string, bool>? Filter = null)
{
   public SearchScope Everywhere => this with { Filter = static _ => true };
   public bool Contains(string path) => Filter?.Invoke(path) ?? IsLocal(path);
   public bool IsLocal(string path) => IndexedSources.ContainsPath(Root, path);
}
