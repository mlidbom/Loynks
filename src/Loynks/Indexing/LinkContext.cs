namespace Loynks.Indexing;

sealed class LinkContext(ILinkSource index, string? directory, IReadOnlyDictionary<string, string>? variables) : ILinkContext
{
   readonly ILinkSource _index = index;
   readonly string? _directory = directory;
   readonly PathVariables _variables = new(variables);

   public event Action Changed
   {
      add => _index.Subscriptions.Add(this, value);
      remove => _index.Subscriptions.Remove(this, value);
   }

   public IReadOnlyList<Destination> Resolve(string reference)
   {
      var snapshot = _index.Current;
      return Matches(snapshot, ScopeIn(snapshot), reference).ToArray();
   }

   public IReadOnlyList<Destination> TypesInNamespace(string reference)
   {
      var snapshot = _index.Current;
      return ScopeIn(snapshot) is { } scope ? snapshot.TypesInNamespace(reference, scope.Root) : [];
   }

   public ValueTask<IReadOnlyList<LinkSpan>> FindLinksAsync(string text, CancellationToken cancellationToken = default)
   {
      var snapshot = _index.Current;
      if (_index.ExternalFiles == null && snapshot.Sources.IsEmpty)
         return cancellationToken.IsCancellationRequested
            ? ValueTask.FromCanceled<IReadOnlyList<LinkSpan>>(cancellationToken)
            : ValueTask.FromResult<IReadOnlyList<LinkSpan>>([]);
      var scope = ScopeIn(snapshot);
      return new(Task.Run(() => TextReferences.Find(text, LinkFor, snapshot, scope, cancellationToken), cancellationToken));

      ILink? LinkFor(string reference)
      {
         var kinds = Matches(snapshot, scope, reference).Select(it => it.Kind).Distinct().ToArray();
         return kinds.Length == 0 ? null : new Link(this, reference, kinds);
      }
   }

   internal SearchScope? ScopeIn(IndexedSources snapshot) =>
      _directory == null ? null : new SearchScope(_directory, snapshot.ScopeOf(_directory));

   IEnumerable<Destination> Matches(IndexedSources snapshot, SearchScope? scope, string reference)
   {
      var position = PositionSuffix.Read(reference, out var path);
      var expanded = _variables.Expand(path);
      if (expanded == null) return [];
      var matches = snapshot.Matches(expanded, scope, _index.ExternalFiles);
      if (expanded != path) matches = matches.Where(it => it.Kind is LinkKind.File);
      return position == null ? matches : matches.Where(it => it.Kind is LinkKind.File)
                                                .Select(it => it with { Position = position });
   }

   sealed class Link(ILinkContext context, string text, IReadOnlyList<LinkKind> kinds) : ILink
   {
      readonly ILinkContext _context = context;
      public string Text { get; } = text;
      public IReadOnlyList<LinkKind> Kinds { get; } = kinds;
      public IReadOnlyList<Destination> Resolve() => _context.Resolve(Text);
   }
}
