namespace Loynks.Indexing;

sealed class LinkContext(FolderIndex index, string directory, IReadOnlyDictionary<string, string>? variables) : ILinkContext
{
   readonly FolderIndex _index = index;
   internal string WorkingDirectory { get; } = directory;
   readonly Dictionary<string, string> _variables = variables == null ? [] : new(variables, StringComparer.OrdinalIgnoreCase);

   public event Action Changed
   {
      add => _index.Subscriptions.Add(this, value);
      remove => _index.Subscriptions.Remove(this, value);
   }

   public IReadOnlyList<Destination> Resolve(string reference)
   {
      var snapshot = _index.Current;
      return Matches(snapshot, snapshot.ScopeOf(WorkingDirectory), reference).ToArray();
   }

   public ValueTask<IReadOnlyList<LinkSpan>> FindLinksAsync(string text, CancellationToken cancellationToken = default)
   {
      var snapshot = _index.Current;
      var scope = snapshot.ScopeOf(WorkingDirectory);
      return new(Task.Run(() => TextReferences.Find(text, LinkFor, cancellationToken), cancellationToken));

      ILink? LinkFor(string reference)
      {
         var kinds = Matches(snapshot, scope, reference).Select(it => it.Kind).Distinct().ToArray();
         return kinds.Length == 0 ? null : new Link(this, reference, kinds);
      }
   }

   IEnumerable<Destination> Matches(IndexedSources snapshot, string scope, string reference) =>
      snapshot.Matches(ExpandVariable(reference), WorkingDirectory, scope);

   string ExpandVariable(string reference)
   {
      // wip: Only indexed paths resolve until background checks of external paths are added.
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
