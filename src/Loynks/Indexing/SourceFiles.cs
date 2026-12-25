using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>The paths and C# declarations at one point in time. Edits share the unchanged entries.</summary>
sealed class SourceFiles(ImmutableDictionary<string, CSharpDeclarations> byPath, IReadOnlySet<string> folders)
{
   readonly ImmutableDictionary<string, CSharpDeclarations> _byPath = byPath;
   readonly IReadOnlySet<string> _folders = folders;

   public static SourceFiles Empty { get; } = new(ImmutableDictionary<string, CSharpDeclarations>.Empty, new HashSet<string>());
   public IEnumerable<DeclaredSymbol> Symbols => _byPath.SelectMany(it => it.Value.In(it.Key));
   public CSharpDeclarations? At(string path) => _byPath.GetValueOrDefault(path);
   public bool CoversFolder(string folder) => _folders.Contains(folder);
   public bool IsEmpty => _folders.Count == 0 && _byPath.Count == 0;

   public SourceFiles WithEdit(string path, CSharpDeclarations? declarations) =>
      new(declarations == null ? _byPath.Remove(path) : _byPath.SetItem(path, declarations), _folders);

   public SourceFiles WithFolders(ChangedFolders changes, SourceFiles current) =>
      new(_byPath, changes.Replacing(_folders, current._folders));

   public SourceFiles Replacing(ChangedFolders changes, SourceFiles current) =>
      new(_byPath.RemoveRange(Paths.Where(changes.Covers)).SetItems(current._byPath),
          changes.Replacing(_folders, current._folders));

   public bool HasSameContentsAs(SourceFiles previous) =>
      _folders.SetEquals(previous._folders) && _byPath.Count == previous._byPath.Count &&
      _byPath.All(it => previous.At(it.Key) == it.Value);

   public IEnumerable<string> Paths => _byPath.Keys;

   /// <summary>What the files declare, once for all the files with the same content.</summary>
   public IReadOnlyList<CSharpDeclarations> DistinctContents =>
      field ??= _byPath.Values.Where(it => it.Declarations.Count > 0).Distinct().ToArray();

   public bool HasSamePathsAs(SourceFiles previous) =>
      _byPath.Count == previous._byPath.Count && Paths.All(previous._byPath.ContainsKey);

   public Dictionary<string, CSharpDeclarations> DeclarationsByContent()
   {
      var known = new Dictionary<string, CSharpDeclarations>(StringComparer.Ordinal);
      foreach (var declarations in _byPath.Values)
         if (declarations.ContentHash is { } hash) known.TryAdd(hash, declarations);
      return known;
   }

   /// <summary>Reuse parses across worktrees and scans by working content. Only the current paths survive the walk.</summary>
   public sealed class Builder(SourceFiles previous, Dictionary<string, CSharpDeclarations>? restored)
   {
      readonly ImmutableDictionary<string, CSharpDeclarations>.Builder _files = ImmutableDictionary.CreateBuilder<string, CSharpDeclarations>();
      readonly Lazy<Dictionary<string, CSharpDeclarations>> _byContent = new(() => restored ?? previous.DeclarationsByContent());

      public void Read(FileSystemInfo file, CancellationToken cancellationToken)
      {
         _files.Add(file.FullName, CSharpDeclarations.Empty);
         if (!file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase)) return;

         var known = _byContent.Value;
         var declarations = CSharpDeclarations.Read(file.FullName, known.GetValueOrDefault, cancellationToken);
         known.TryAdd(declarations.ContentHash!, declarations);
         _files[file.FullName] = declarations;
      }

      public SourceFiles Build(IReadOnlySet<string> folders) => new(_files.ToImmutable(), folders);
   }
}
