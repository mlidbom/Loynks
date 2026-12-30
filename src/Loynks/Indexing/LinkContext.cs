using Loynks.Indexing.Diffs;
using Loynks.Indexing.Searching;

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
      return Destinations(snapshot, Matches(snapshot, ScopeIn(snapshot), reference));
   }

   /// <summary>Unlike <see cref="Resolve"/>, leaves out the files that <see cref="SnameFilterConfig.ExcludeSingleWordFiles"/> excludes.</summary>
   IReadOnlyList<Destination> ResolveInText(string spelling)
   {
      var snapshot = _index.Current;
      var snameFilter = new SnameFilter(_index.SnameFilter, message: spelling);
      return Destinations(snapshot, MatchesInText(snapshot, ScopeIn(snapshot), spelling, snameFilter));
   }

   Destination[] Destinations(IndexedSources snapshot, ReferenceMatches matches)
   {
      return matches.Destinations(RootOf).ToArray();

      string? RootOf(string path) => snapshot.Checkouts.RootOf(Path.GetDirectoryName(path.AsSpan())) ?? _directory;
   }

   public ValueTask<IReadOnlyList<IReference>> FindLinksAsync(string text, CancellationToken cancellationToken = default)
   {
      var snapshot = _index.Current;
      if (_index.ExternalFiles == null && snapshot.Sources.IsEmpty)
         return cancellationToken.IsCancellationRequested
            ? ValueTask.FromCanceled<IReadOnlyList<IReference>>(cancellationToken)
            : ValueTask.FromResult<IReadOnlyList<IReference>>([]);
      return new(Task.Run(() => Find(text, snapshot, cancellationToken), cancellationToken));
   }

   public ValueTask<SearchResult> SearchFilesAsync(string typed, int maxHits, CancellationToken cancellationToken = default) =>
      SearchAsync(it => new FileSearch(it), typed, maxHits, cancellationToken);

   public ValueTask<SearchResult> SearchSymbolsAsync(string typed, int maxHits, Func<LinkKind, bool>? includesKind = null,
                                                     CancellationToken cancellationToken = default) =>
      SearchAsync(it => new SymbolSearch(it, includesKind ?? (_ => true)), typed, maxHits, cancellationToken);

   ValueTask<SearchResult> SearchAsync(Func<SearchedSources, NameSearch> createSearch, string typed, int maxHits,
                                       CancellationToken cancellationToken)
   {
      ArgumentOutOfRangeException.ThrowIfNegative(maxHits);
      var snapshot = _index.Current;
      if (ScopeIn(snapshot) is not { } scope) return ValueTask.FromResult(new SearchResult([], 0));
      var search = createSearch(new SearchedSources(snapshot, scope, _index.Folders));
      return new(Task.Run(() => search.Find(typed, maxHits, cancellationToken), cancellationToken));
   }

   IReadOnlyList<IReference> Find(string text, IndexedSources snapshot, CancellationToken cancellationToken)
   {
      var scope = ScopeIn(snapshot);
      var snameFilter = new SnameFilter(_index.SnameFilter, text);
      var message = new MessageFiles(_index, _variables);
      var diffHeaders = new DiffHeaders(text);
      var local = LinksIn(scope, LocalLink);
      var siblings = message.Find(snapshot, cancellationToken);
      if (siblings != null)
         local = LinksIn(scope, spelling => siblings.GetValueOrDefault(spelling) ?? LinkFor(snapshot, scope, spelling, snameFilter));

      // Scan the text once across all roots, regardless of how many worktrees the index watches.
      var acrossFolders = scope?.Everywhere;
      var all = acrossFolders == null ? local : LinksIn(acrossFolders, Everywhere);
      return Reference.Combine(this, text, all, local, cancellationToken);

      IReadOnlyList<LinkSpan> LinksIn(SearchScope? searched, Func<string, ILink?> linkFor) =>
         diffHeaders.LinkPaths(TextReferences.Find(text, linkFor, snapshot, searched, snameFilter, cancellationToken),
                               path => FindFileInDiff(snapshot, searched, path));

      ILink? LocalLink(string spelling)
      {
         var link = LinkFor(snapshot, scope, spelling, snameFilter);
         message.Consider(spelling, link != null);
         return link;
      }

      ILink? Everywhere(string spelling) =>
         LinkFor(snapshot, acrossFolders, spelling, snameFilter) ?? siblings?.GetValueOrDefault(spelling);
   }

   internal bool IncludesSymbols => _directory != null;

   internal SearchScope? ScopeIn(IndexedSources snapshot) =>
      _directory == null ? null : new SearchScope(_directory, snapshot.Checkouts.RootOf(_directory) ?? _directory);

   internal ReferenceResolution CurrentResolution(string message) =>
      new(this, _index.Current, _index.Folders, new SnameFilter(_index.SnameFilter, message));

   FileInDiff? FindFileInDiff(IndexedSources snapshot, SearchScope? scope, WrittenPath path)
   {
      var file = new FileInDiff(_index, this, path);
      return file.ExistsIn(snapshot, scope) ? file : null;
   }

   internal ILink? LinkFor(IndexedSources snapshot, SearchScope? scope, string spelling, SnameFilter snameFilter)
   {
      var kinds = MatchesInText(snapshot, scope, spelling, snameFilter).Kinds();
      return kinds.Count == 0 ? null : new Link(this, spelling, kinds);
   }

   internal ReferenceMatches MatchesInText(IndexedSources snapshot, SearchScope? scope, string spelling, SnameFilter snameFilter)
   {
      var matches = Matches(snapshot, scope, spelling);
      return snameFilter.ExcludesFiles(spelling) ? matches with { Files = [] } : matches;
   }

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
      var files = expansion.Paths.SelectMany(path => snapshot.FilesMatching(path, scope, _index.ExternalFiles)).Distinct().ToArray();
      return expansion.Resolution == VariableResolution.FirstExisting ? files.Take(1) : files;
   }

   sealed class Link(LinkContext context, string text, IReadOnlyList<LinkKind> kinds) : ILink
   {
      readonly LinkContext _context = context;
      public string Text { get; } = text;
      public IReadOnlyList<LinkKind> Kinds { get; } = kinds;
      public IReadOnlyList<Destination> Resolve() => _context.ResolveInText(Text);
   }
}
