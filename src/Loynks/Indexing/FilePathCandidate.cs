namespace Loynks.Indexing;

/// <summary>What a reference has to be like for Loynks to look for a file with that path.</summary>
static class FilePathCandidate
{
   /// <summary>
   /// About half of the 32,767 characters that Windows allows in a full path, which leaves room for the folder that a relative one
   /// starts from. <see cref="Path.GetFullPath(string)"/> throws a <see cref="PathTooLongException"/> for a longer path.
   /// </summary>
   const int MaxLength = 16_000;

   public static bool IsValid(string reference) =>
      reference.Length <= MaxLength && !IsOnNetwork(reference) && !reference.Contains('\0', StringComparison.Ordinal);

   static bool IsOnNetwork(string reference) => reference is ['/' or '\\', '/' or '\\', ..];
}
