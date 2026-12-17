namespace Loynks.Indexing;

/// <summary>
/// Overloads share an <see cref="Fname"/> for matching. Each has its own signature
/// and position in <see cref="Destination"/>.
/// </summary>
readonly record struct DeclaredSymbol(string Fname, Destination Destination)
{
   public bool Matches(string reference)
   {
      if (!Fname.EndsWith(reference, StringComparison.Ordinal)) return false;
      var start = Fname.Length - reference.Length;
      return start == 0 || Fname[start - 1] == '.';
   }
}
