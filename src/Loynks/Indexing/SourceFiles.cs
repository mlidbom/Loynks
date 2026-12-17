using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>The paths and C# declarations at one point in time. Edits share the unchanged entries.</summary>
sealed class SourceFiles(ImmutableDictionary<string, CSharpDeclarations> byPath)
{
   readonly ImmutableDictionary<string, CSharpDeclarations> _byPath = byPath;

   public static SourceFiles Empty { get; } = new(ImmutableDictionary<string, CSharpDeclarations>.Empty);
   public IEnumerable<Destination> Files => _byPath.Keys.Select(it => new Destination(new LinkKind.File(), it, null, null));
   public IEnumerable<DeclaredSymbol> Symbols => _byPath.SelectMany(it => it.Value.In(it.Key));
   public CSharpDeclarations? At(string path) => _byPath.GetValueOrDefault(path);

   public SourceFiles WithEdit(string path, CSharpDeclarations declarations) => new(_byPath.SetItem(path, declarations));

   public bool HasSameContentsAs(SourceFiles previous) =>
      _byPath.Count == previous._byPath.Count && _byPath.All(it => previous.At(it.Key) == it.Value);

   public IEnumerable<string> Paths => _byPath.Keys;

   public bool HasSamePathsAs(SourceFiles previous) =>
      _byPath.Count == previous._byPath.Count && Paths.All(previous._byPath.ContainsKey);

   /// <summary>Reuse parses across worktrees and scans by working content. Only the current paths survive the walk.</summary>
   public sealed class Builder
   {
      readonly ImmutableDictionary<string, CSharpDeclarations>.Builder _files = ImmutableDictionary.CreateBuilder<string, CSharpDeclarations>();
      readonly Dictionary<string, CSharpDeclarations> _byContent = new(StringComparer.Ordinal);

      public Builder(SourceFiles previous)
      {
         foreach (var declarations in previous._byPath.Values)
            if (declarations.ContentHash is { } hash) _byContent.TryAdd(hash, declarations);
      }

      public void Read(FileSystemInfo file, CancellationToken cancellationToken)
      {
         _files.Add(file.FullName, CSharpDeclarations.Empty);
         if (!file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase)) return;

         var declarations = CSharpDeclarations.Read(file.FullName, _byContent.GetValueOrDefault, cancellationToken);
         _byContent.TryAdd(declarations.ContentHash!, declarations);
         _files[file.FullName] = declarations;
      }

      public SourceFiles Build() => new(_files.ToImmutable());
   }
}
