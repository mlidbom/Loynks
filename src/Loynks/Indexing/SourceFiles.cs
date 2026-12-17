using System.Security.Cryptography;

namespace Loynks.Indexing;

/// <summary>
/// The paths in one scan and the C# declarations at each. Reuse a parse from this scan or the previous
/// one only when the working file has the same bytes. An unstaged edit may preserve both size and timestamp.
/// </summary>
sealed class SourceFiles
{
   readonly Dictionary<string, CSharpDeclarations> _byPath = new(StringComparer.Ordinal);
   readonly Dictionary<string, CSharpDeclarations> _byContent = new(StringComparer.Ordinal);

   public IEnumerable<Destination> Files => _byPath.Keys.Select(it => new Destination(new LinkKind.File(), it, null, null));
   public IEnumerable<DeclaredSymbol> Symbols => _byPath.SelectMany(it => it.Value.In(it.Key));

   public void Read(FileSystemInfo file, SourceFiles previous, CancellationToken cancellationToken)
   {
      _byPath.Add(file.FullName, CSharpDeclarations.Empty);
      if (file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
         _byPath[file.FullName] = DeclarationsIn(file.FullName, previous, cancellationToken);
   }

   CSharpDeclarations DeclarationsIn(string path, SourceFiles previous, CancellationToken cancellationToken)
   {
      var bytes = ReadBytes(path);
      var hash = Convert.ToHexString(SHA256.HashData(bytes));
      if (_byContent.TryGetValue(hash, out var declarations)) return declarations;
      if (!previous._byContent.TryGetValue(hash, out declarations))
      {
         using var reader = new StreamReader(new MemoryStream(bytes, writable: false));
         declarations = new CSharpDeclarations(reader.ReadToEnd(), cancellationToken);
      }

      _byContent.Add(hash, declarations);
      return declarations;
   }

   static byte[] ReadBytes(string path)
   {
      using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
      var bytes = GC.AllocateUninitializedArray<byte>(checked((int)file.Length));
      file.ReadExactly(bytes);
      return bytes;
   }

   public bool HasSameContentsAs(SourceFiles previous) =>
      _byPath.Count == previous._byPath.Count && _byPath.All(it => previous._byPath.GetValueOrDefault(it.Key) == it.Value);

   public bool MatchesSameReferencesAs(SourceFiles previous) =>
      _byPath.Count == previous._byPath.Count &&
      _byPath.All(it => previous._byPath.TryGetValue(it.Key, out var before) && it.Value.MatchesSameReferencesAs(before));
}
