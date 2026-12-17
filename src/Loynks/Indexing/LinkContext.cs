namespace Loynks.Indexing;

sealed class LinkContext(FolderIndex index, string directory, IReadOnlyDictionary<string, string>? variables) : ILinkContext
{
   readonly FolderIndex _index = index;
   readonly string _directory = directory;
   readonly Dictionary<string, string> _variables = variables == null ? [] : new(variables, StringComparer.OrdinalIgnoreCase);

   public event Action Changed
   {
      add => _index.Changed += value;
      remove => _index.Changed -= value;
   }

   public IReadOnlyList<Destination> Resolve(string reference)
   {
      var snapshot = _index.Current;
      return Matches(snapshot, snapshot.ScopeOf(_directory), reference).ToArray();
   }

   public ValueTask<IReadOnlyList<LinkSpan>> FindLinksAsync(string text, CancellationToken cancellationToken = default)
   {
      var snapshot = _index.Current;
      var scope = snapshot.ScopeOf(_directory);
      return new(Task.Run(() => TextReferences.Find(text, LinkFor, cancellationToken), cancellationToken));

      ILink? LinkFor(string reference)
      {
         var kinds = Matches(snapshot, scope, reference).Select(it => it.Kind).Distinct().ToArray();
         return kinds.Length == 0 ? null : new Link(this, reference, kinds);
      }
   }

   IEnumerable<Destination> Matches(IndexedSources snapshot, string scope, string reference) =>
      snapshot.Matches(ExpandVariable(reference), _directory, scope);

   string ExpandVariable(string reference)
   {
      // wip: Only paths in the initial index resolve until background checks of external paths are added.
      if (reference is not ['%', ..]) return reference;
      var end = reference.IndexOf('%', 1, StringComparison.Ordinal);
      if (end < 2) return reference;
      var key = reference[1..end];
      var value = _variables.GetValueOrDefault(key) ?? Environment.GetEnvironmentVariable(key);
      return value == null ? reference : value + reference[(end + 1)..];
   }

   sealed class Link(ILinkContext context, string text, IReadOnlyList<LinkKind> kinds) : ILink
   {
      readonly ILinkContext _context = context;
      public string Text { get; } = text;
      public IReadOnlyList<LinkKind> Kinds { get; } = kinds;
      public IReadOnlyList<Destination> Resolve() => _context.Resolve(Text);
   }
}
