using System.Security.Cryptography;

namespace Loynks.Indexing;

/// <summary>Declarations shared by all files with the same content. Each worktree supplies its own path.</summary>
sealed class CSharpDeclarations
{
   internal readonly record struct Declaration(string Fname, LinkKind Kind, FilePosition Position, string Signature);
   public IReadOnlyList<Declaration> Declarations { get; }

   public IEnumerable<string> Fnames => Declarations.Select(it => it.Fname);

   public static CSharpDeclarations Empty { get; } = new(null, []);

   public string? ContentHash { get; }

   public static CSharpDeclarations Read(string path, Func<string, CSharpDeclarations?> reuse, CancellationToken cancellationToken)
   {
      var bytes = ReadBytes(path);
      var hash = Convert.ToHexString(SHA256.HashData(bytes));
      if (reuse(hash) is { } known) return known;
      using var reader = new StreamReader(new MemoryStream(bytes, writable: false));
      return new CSharpDeclarations(hash, CSharpDeclarationReader.Read(reader.ReadToEnd(), cancellationToken));
   }

   static byte[] ReadBytes(string path)
   {
      using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      var bytes = GC.AllocateUninitializedArray<byte>(checked((int)file.Length));
      file.ReadExactly(bytes);
      return bytes;
   }

   public IEnumerable<DeclaredSymbol> In(string file) =>
      Declarations.Select(it => new DeclaredSymbol(it.Fname, new Destination(it.Kind, file, it.Position, it.Signature)));

   public bool MatchesSameReferencesAs(CSharpDeclarations other) =>
      this == other || References.SequenceEqual(other.References);

   IEnumerable<(string, LinkKind)> References => Declarations.Select(it => (it.Fname, it.Kind));

   internal CSharpDeclarations(string? hash, IReadOnlyList<Declaration> declarations)
   {
      ContentHash = hash;
      Declarations = declarations;
   }
}
