using System.Security.Cryptography;
using System.Text;
using Member = Loynks.LinkKind.Symbol.Member;
using Type = Loynks.LinkKind.Symbol.Type;

namespace Loynks.Indexing;

/// <summary>Persists one declaration list per SHA-256 content hash. Paths and Git state never enter the format.</summary>
static class CachedDeclarations
{
   // Change the version when the declaration reader, kind table or wire format changes.
   static ReadOnlySpan<byte> Version => "Loynks declarations v3\n"u8;

   static readonly LinkKind[] Kinds =
   [
      new LinkKind.Namespace(),
      new Type.Class(), new Type.RecordClass(), new Type.Struct(), new Type.RecordStruct(),
      new Type.Interface(), new Type.Enum(), new Type.Delegate(), new Type.Union(),
      new Member.Field(), new Member.Constant(), new Member.EnumMember(), new Member.Property(),
      new Member.Indexer(), new Member.Event(), new Member.Method(), new Member.Constructor(),
      new Member.StaticConstructor(), new Member.Finalizer(), new Member.Operator(), new Member.ConversionOperator()
   ];

   static readonly Dictionary<LinkKind, byte> KindIds = Kinds.Select((kind, i) => (kind, id: checked((byte)i)))
                                                            .ToDictionary(it => it.kind, it => it.id);

   /// <summary>The checksum comes before the contents, but is known only after them. It then replaces a placeholder.</summary>
   public static void Write(string path, IReadOnlyDictionary<string, CSharpDeclarations> files, CancellationToken stopping)
   {
      using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write);
      output.Write(Version);
      output.Write(new byte[SHA256.HashSizeInBytes]);

      using var checksum = SHA256.Create();
      using (var contents = new CryptoStream(output, checksum, CryptoStreamMode.Write, leaveOpen: true))
      using (var buffered = new BufferedStream(contents, bufferSize: 64 * 1024)) // Hashing each value by itself takes four times as long.
      using (var writer = new BinaryWriter(buffered, Encoding.UTF8))
         WriteContents(writer, files, stopping);

      output.Position = Version.Length;
      output.Write(checksum.Hash!);
   }

   static void WriteContents(BinaryWriter writer, IReadOnlyDictionary<string, CSharpDeclarations> files, CancellationToken stopping)
   {
      foreach (var (hash, file) in files)
      {
         stopping.ThrowIfCancellationRequested();
         writer.Write(Convert.FromHexString(hash));
         writer.Write(file.Declarations.Count);
         foreach (var declaration in file.Declarations)
         {
            writer.Write(KindIds[declaration.Kind]);
            writer.Write(declaration.Fname);
            writer.Write(declaration.Signature == declaration.Fname ? "" : declaration.Signature);
            writer.Write(declaration.Position.Line);
            writer.Write(declaration.Position.Column!.Value);
         }
      }
   }

   public static Dictionary<string, CSharpDeclarations>? Read(byte[] bytes, CancellationToken stopping)
   {
      const int digestSize = SHA256.HashSizeInBytes;
      var offset = Version.Length + digestSize;
      if (bytes.Length < offset || !bytes.AsSpan().StartsWith(Version)) return null;
      var checksum = bytes.AsSpan(Version.Length, digestSize);
      if (!checksum.SequenceEqual(SHA256.HashData(bytes.AsSpan(offset)))) return null;

      var result = new Dictionary<string, CSharpDeclarations>(StringComparer.Ordinal);
      using var contents = new MemoryStream(bytes, offset, bytes.Length - offset, writable: false);
      using var reader = new BinaryReader(contents);
      while (contents.Position < contents.Length)
      {
         stopping.ThrowIfCancellationRequested();
         var hash = Convert.ToHexString(reader.ReadBytes(digestSize));
         var declarations = new CSharpDeclarations.Declaration[reader.ReadInt32()];
         for (var i = 0; i < declarations.Length; i++)
         {
            var kind = Kinds[reader.ReadByte()];
            var fname = reader.ReadString();
            var signature = reader.ReadString();
            var position = new FilePosition(reader.ReadInt32(), reader.ReadInt32());
            declarations[i] = new(fname, kind, position, signature.Length == 0 ? fname : signature);
         }
         result.Add(hash, new CSharpDeclarations(hash, declarations));
      }
      return result;
   }
}
