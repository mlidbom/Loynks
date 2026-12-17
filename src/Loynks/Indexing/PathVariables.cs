namespace Loynks.Indexing;

/// <summary>Expands a leading path variable using the environment of the view that owns the text.</summary>
sealed class PathVariables(IReadOnlyDictionary<string, string>? variables)
{
   public const string Pattern = @"%\w+%|\$\{\w+\}|\$(?i:env:)?\w+";
   readonly Dictionary<string, string> _variables = variables == null ? [] : new(variables, StringComparer.OrdinalIgnoreCase);

   public string? Expand(string reference)
   {
      if (reference.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
         return Uri.UnescapeDataString(reference[8..]);
      if (reference is ['/', var drive, '/', ..] && char.IsAsciiLetter(drive))
         return drive + ":" + reference[2..];
      if (reference.StartsWith("/tmp/", StringComparison.Ordinal)) return FromVariable("TEMP", 4);
      if (reference is ['~', '/' or '\\', ..]) return FromVariable("HOME", 1);

      if (reference is ['%', ..])
      {
         var end = reference.IndexOf('%', 1, StringComparison.Ordinal);
         if (end > 1 && end + 1 < reference.Length && reference[end + 1] is '/' or '\\')
            return FromVariable(reference[1..end], end + 1);
      }
      if (reference is ['$', ..])
      {
         var start = reference.StartsWith("$env:", StringComparison.OrdinalIgnoreCase) ? 5 : 1;
         var end = reference.AsSpan().IndexOfAny('/', '\\');
         if (end > 3 && reference[1] == '{' && reference[end - 1] == '}')
            return FromVariable(reference[2..(end - 1)], end);
         if (end > start) return FromVariable(reference[start..end], end);
      }
      return reference;

      string? FromVariable(string key, int end)
      {
         var value = _variables.GetValueOrDefault(key) ?? Environment.GetEnvironmentVariable(key);
         if (key == "HOME" && value == null) value = Environment.GetEnvironmentVariable("USERPROFILE");
         if (value != null) return value + reference[end..];
         // A script-local variable can leave a useful checkout suffix. Never turn it
         // into an absolute path or guess a value outside the supplied search scope.
         var suffix = reference[(end + 1)..];
         return Path.IsPathRooted(suffix) ? null : suffix;
      }
   }
}
