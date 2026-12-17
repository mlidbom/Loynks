namespace Loynks.Indexing;

/// <summary>Outermost folders to read again. Each walk also covers all the changes inside it.</summary>
sealed class ChangedFolders
{
   readonly HashSet<string> _folders = new(StringComparer.OrdinalIgnoreCase);

   public IEnumerable<string> Roots => _folders.Where(it => !Covers(Path.GetDirectoryName(it.AsSpan())));

   public void Include(string folder) => _folders.Add(folder);

   public bool Covers(string path) => Covers(path.AsSpan());

   bool Covers(ReadOnlySpan<char> path)
   {
      var folders = _folders.GetAlternateLookup<ReadOnlySpan<char>>();
      for (var candidate = path; !candidate.IsEmpty; candidate = Path.GetDirectoryName(candidate))
         if (folders.Contains(candidate)) return true;
      return false;
   }

   public IReadOnlySet<string> Replacing(IEnumerable<string> previous, IEnumerable<string> current)
   {
      var result = previous.Where(it => !Covers(it)).ToHashSet(StringComparer.OrdinalIgnoreCase);
      result.UnionWith(current);
      return result;
   }
}
