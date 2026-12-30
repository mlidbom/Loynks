namespace Loynks.Indexing.Diffs;

/// <summary>
/// A link to a file by its path in one of the <see cref="DiffHeaders"/>. git writes the path from the root of the checkout, so a
/// file there is the one, even when the paths of others end the same way.<br/>
/// People and AIs shorten such paths. Without a file at the root, all those whose paths end this way match, as for other paths.
/// </summary>
sealed class FileInDiff(ILinkSource source, LinkContext context, WrittenPath path) : ILink
{
   readonly ILinkSource _source = source;
   readonly LinkContext _context = context;
   readonly string _path = path.FilePath;

   public string Text { get; } = path.Text;
   public IReadOnlyList<LinkKind> Kinds { get; } = [new LinkKind.File()];

   public bool ExistsIn(IndexedSources snapshot, SearchScope? scope) => FilesIn(snapshot, scope).Any();

   public IReadOnlyList<Destination> Resolve()
   {
      var snapshot = _source.Current;
      var scope = _context.ScopeIn(snapshot);
      return DestinationsIn(snapshot, scope, new Origins(snapshot, scope, _source.Folders)).ToArray();
   }

   public IEnumerable<Destination> DestinationsIn(IndexedSources snapshot, SearchScope? scope, Origins origins)
   {
      return FilesIn(snapshot, scope).GroupBy(it => origins.Of(it.FilePath).Root, StringComparer.OrdinalIgnoreCase)
                                     .SelectMany(it => FileAtRoot(it) is { } file ? [file] : it.AsEnumerable());

      Destination? FileAtRoot(IGrouping<string?, Destination> checkout)
      {
         var path = Path.Join(checkout.Key, _path).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
         return checkout.FirstOrDefault(it => it.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase));
      }
   }

   IEnumerable<Destination> FilesIn(IndexedSources snapshot, SearchScope? scope) =>
      snapshot.FilesMatching(_path, scope, _source.ExternalFiles);
}
