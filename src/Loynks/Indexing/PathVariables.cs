namespace Loynks.Indexing;

/// <summary>Expands a leading path variable using the environment of the view that owns the text.</summary>
sealed class PathVariables
{
   public const string Pattern = @"%\w+%|\$\{\w+\}|\$(?i:env:)?\w+";
   public readonly record struct Expansion(string[] Paths, VariableResolution Resolution = VariableResolution.AllMatches);
   readonly Dictionary<string, Expansion> _variables;

   public PathVariables(IReadOnlyDictionary<string, string>? variables)
   {
      _variables = new(StringComparer.OrdinalIgnoreCase);
      if (variables != null)
         foreach (var (key, value) in variables) _variables.Add(key, new Expansion([value]));
   }

   PathVariables(Dictionary<string, Expansion> variables) => _variables = variables;

   public PathVariables WithVariable(string key, IEnumerable<string> values, VariableResolution resolution) =>
      new(new Dictionary<string, Expansion>(_variables, StringComparer.OrdinalIgnoreCase)
      {
         [key] = new Expansion(values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), resolution)
      });

   public Expansion? Expand(string reference)
   {
      if (reference.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
         return new Expansion([Uri.UnescapeDataString(reference[8..])]);
      if (reference is ['/', var drive, '/', ..] && char.IsAsciiLetter(drive))
         return new Expansion([drive + ":" + reference[2..]]);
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
      return null;

      Expansion FromVariable(string key, int end)
      {
         if (_variables.TryGetValue(key, out var supplied))
            return new Expansion(supplied.Paths.Select(folder => folder + reference[end..]).ToArray(), supplied.Resolution);
         var value = Environment.GetEnvironmentVariable(key);
         if (key == "HOME" && value == null) value = Environment.GetEnvironmentVariable("USERPROFILE");
         if (value != null) return new Expansion([value + reference[end..]]);
         // A script-local variable can leave a useful checkout suffix. Never turn it
         // into an absolute path or guess a value outside the supplied search scope.
         var suffix = reference[(end + 1)..];
         return new Expansion(Path.IsPathRooted(suffix) ? [] : [suffix]);
      }
   }
}
