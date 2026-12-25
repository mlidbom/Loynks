using Declaration = Loynks.Indexing.CSharpDeclarations.Declaration;

namespace Loynks.Indexing.Searching;

/// <summary>
/// Compares a <see cref="Declaration"/> once for the copies of its file in several worktrees, which share it. Copies are close
/// together among the symbols with one sname, so remembering a few is enough.
/// </summary>
sealed class RecentMatches(Func<Declaration, MatchQuality?> match)
{
   readonly Func<Declaration, MatchQuality?> _match = match;
   readonly (Declaration? Declaration, MatchQuality? Quality)[] _recent = new (Declaration?, MatchQuality?)[8];
   int _oldest;

   public MatchQuality? QualityOf(Declaration declaration)
   {
      foreach (var (known, quality) in _recent)
         if (ReferenceEquals(known, declaration)) return quality;

      var match = _match(declaration);
      _recent[_oldest] = (declaration, match);
      _oldest = (_oldest + 1) % _recent.Length;
      return match;
   }
}
