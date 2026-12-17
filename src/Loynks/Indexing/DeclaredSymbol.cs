namespace Loynks.Indexing;

/// <summary>
/// A worktree supplies only the file path. The spelling, kind, signature and position
/// belong to the shared <see cref="Declaration"/>.
/// </summary>
readonly record struct DeclaredSymbol(string FilePath, CSharpDeclarations.Declaration Declaration)
{
   string Fname => Declaration.Fname;

   public bool Matches(string reference)
   {
      if (!Fname.EndsWith(reference, StringComparison.Ordinal)) return false;
      var start = Fname.Length - reference.Length;
      return start == 0 || Fname[start - 1] == '.';
   }

   /// <summary>Length of the longest common ending made of complete dotted segments.</summary>
   public int MatchingSuffixLength(ReadOnlySpan<char> reference)
   {
      var best = 0;
      var limit = Math.Min(Fname.Length, reference.Length);
      for (var length = 1; length <= limit && Fname[^length] == reference[^length]; length++)
      {
         if ((length == Fname.Length || Fname[^(length + 1)] == '.') &&
             (length == reference.Length || reference[^(length + 1)] == '.')) best = length;
      }
      return best;
   }
}
