namespace Loynks.Indexing;

sealed class LinkContext(ILinkSource index, string? directory, PathVariables variables) : ILinkContext
{
   readonly ILinkSource _index = index;
   readonly string? _directory = directory;
   readonly PathVariables _variables = variables;

   public LinkContext(ILinkSource index, string? directory, IReadOnlyDictionary<string, string>? variables)
      : this(index, directory, new PathVariables(variables)) {}

   public ILinkContext WithVariable(string variable, IEnumerable<string> values,
                                    VariableResolution resolution = VariableResolution.AllMatches) =>
      new LinkContext(_index, _directory, _variables.WithVariable(variable, values, resolution));

   public event Action Changed
   {
      add => _index.Subscriptions.Add(this, value);
      remove => _index.Subscriptions.Remove(this, value);
   }

   public IReadOnlyList<Destination> Resolve(string reference)
   {
      var snapshot = _index.Current;
      return Matches(snapshot, ScopeIn(snapshot), reference).Destinations();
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
      return new(Task.Run(Scan, cancellationToken));

      IReadOnlyList<LinkSpan> Scan()
      {
         var message = new MessageFiles(_index, _variables);
         var links = TextReferences.Find(text, FindOrdinaryLink, snapshot, scope, cancellationToken);
         var siblings = message.Find(snapshot, cancellationToken);
         if (siblings == null) return links;
         return TextReferences.Find(text, reference => siblings.GetValueOrDefault(reference) ?? LinkFor(reference),
                                    snapshot, scope, cancellationToken);

         ILink? FindOrdinaryLink(string reference)
         {
            var link = LinkFor(reference);
            message.Consider(reference, link != null);
            return link;
         }
      }

      ILink? LinkFor(string reference)
      {
         var kinds = Matches(snapshot, scope, reference).Kinds();
         return kinds.Count == 0 ? null : new Link(this, reference, kinds);
      }
   }

   internal SearchScope? ScopeIn(IndexedSources snapshot) =>
      _directory == null ? null : new SearchScope(_directory, snapshot.ScopeOf(_directory));

   ReferenceMatches Matches(IndexedSources snapshot, SearchScope? scope, string reference)
   {
      var position = PositionSuffix.Read(reference, out var path);
      var expansion = _variables.Expand(path);
      var files = expansion is { } expanded
         ? ExpandedFiles(expanded, snapshot, scope)
         : snapshot.FilesMatching(path, scope, _index.ExternalFiles);
      if (position != null) return new(files.Select(it => it with { Position = position }), []);
      return new(files, expansion == null ? snapshot.SymbolsMatching(reference, scope) : []);
   }

   IEnumerable<Destination> ExpandedFiles(PathVariables.Expansion expansion, IndexedSources snapshot, SearchScope? scope)
   {
      // Request every candidate before returning. Catch-up must cover the fallback even
      // if the first file still existed when the client last asked.
      var files = expansion.Paths.SelectMany(path => snapshot.FilesMatching(path, scope, _index.ExternalFiles)).Distinct().ToArray();
      return expansion.Resolution == VariableResolution.FirstExisting ? files.Take(1) : files;
   }

   sealed class Link(ILinkContext context, string text, IReadOnlyList<LinkKind> kinds) : ILink
   {
      readonly ILinkContext _context = context;
      public string Text { get; } = text;
      public IReadOnlyList<LinkKind> Kinds { get; } = kinds;
      public IReadOnlyList<Destination> Resolve() => _context.Resolve(Text);
   }
}
