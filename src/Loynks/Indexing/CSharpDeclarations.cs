using System.Security.Cryptography;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Loynks.Indexing;

/// <summary>Declarations shared by all files with the same content. Each worktree supplies its own path.</summary>
sealed class CSharpDeclarations
{
   readonly record struct Declaration(string Fname, LinkKind Kind, FilePosition Position, string Signature);
   readonly List<Declaration> _declarations = [];

   public IEnumerable<string> Fnames => _declarations.Select(it => it.Fname);

   public static CSharpDeclarations Empty { get; } = new();
   CSharpDeclarations() {}

   public string? ContentHash { get; }

   public static CSharpDeclarations Read(string path, Func<string, CSharpDeclarations?> reuse, CancellationToken cancellationToken)
   {
      var bytes = ReadBytes(path);
      var hash = Convert.ToHexString(SHA256.HashData(bytes));
      if (reuse(hash) is { } known) return known;
      using var reader = new StreamReader(new MemoryStream(bytes, writable: false));
      return new CSharpDeclarations(hash, reader.ReadToEnd(), cancellationToken);
   }

   static byte[] ReadBytes(string path)
   {
      using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      var bytes = GC.AllocateUninitializedArray<byte>(checked((int)file.Length));
      file.ReadExactly(bytes);
      return bytes;
   }

   public IEnumerable<DeclaredSymbol> In(string file) =>
      _declarations.Select(it => new DeclaredSymbol(it.Fname, new Destination(it.Kind, file, it.Position, it.Signature)));

   public bool MatchesSameReferencesAs(CSharpDeclarations other) =>
      this == other || References.SequenceEqual(other.References);

   IEnumerable<(string, LinkKind)> References => _declarations.Select(it => (it.Fname, it.Kind));

   CSharpDeclarations(string hash, string source, CancellationToken cancellationToken)
   {
      ContentHash = hash;
      var root = ParseAllBranches(source, cancellationToken);
      ReadMembers(root.Members, "");

      void ReadMembers(SyntaxList<MemberDeclarationSyntax> members, string prefix)
      {
         foreach (var member in members)
         {
            cancellationToken.ThrowIfCancellationRequested();
            switch (member)
            {
               case BaseNamespaceDeclarationSyntax ns:
                  ReadMembers(ns.Members, ReadNamespace(ns.Name, prefix));
                  break;
               case ExtensionBlockDeclarationSyntax block:
                  ReadMembers(block.Members, prefix);
                  break;
               case TypeDeclarationSyntax type:
                  Add(type.Identifier, prefix, KindOf(type));
                  ReadMembers(type.Members, prefix + type.Identifier.ValueText + ".");
                  break;
               case EnumDeclarationSyntax enumeration:
                  Add(enumeration.Identifier, prefix, new LinkKind.Symbol.Type.Enum());
                  var enumPrefix = prefix + enumeration.Identifier.ValueText + ".";
                  foreach (var value in enumeration.Members)
                     Add(value.Identifier, enumPrefix, new LinkKind.Symbol.Member.EnumMember());
                  break;
               case DelegateDeclarationSyntax callback:
                  Add(callback.Identifier, prefix, new LinkKind.Symbol.Type.Delegate());
                  break;
               case MethodDeclarationSyntax method:
                  Add(method.Identifier, prefix, new LinkKind.Symbol.Member.Method(), ParametersOf(method));
                  break;
               case PropertyDeclarationSyntax property:
                  Add(property.Identifier, prefix, new LinkKind.Symbol.Member.Property());
                  break;
               case BaseFieldDeclarationSyntax field:
                  var kind = KindOf(field);
                  foreach (var variable in field.Declaration.Variables)
                     Add(variable.Identifier, prefix, kind);
                  break;
               case EventDeclarationSyntax @event:
                  Add(@event.Identifier, prefix, new LinkKind.Symbol.Member.Event());
                  break;
            }
         }
      }

      string ReadNamespace(NameSyntax name, string prefix)
      {
         foreach (var identifier in name.DescendantTokens().Where(it => it.IsKind(SyntaxKind.IdentifierToken)))
         {
            Add(identifier, prefix, new LinkKind.Namespace());
            prefix += identifier.ValueText + ".";
         }
         return prefix;
      }

      void Add(SyntaxToken identifier, string prefix, LinkKind kind, string parameters = "")
      {
         if (identifier.IsMissing) return;
         var fname = prefix + identifier.ValueText;
         var start = identifier.GetLocation().GetLineSpan().StartLinePosition;
         var position = new FilePosition(start.Line + 1, start.Character + 1);
         _declarations.Add(new Declaration(fname, kind, position, fname + parameters));
      }
   }

   static LinkKind.Symbol.Member KindOf(BaseFieldDeclarationSyntax field) => field switch
   {
      EventFieldDeclarationSyntax => new LinkKind.Symbol.Member.Event(),
      _ when field.Modifiers.Any(SyntaxKind.ConstKeyword) => new LinkKind.Symbol.Member.Constant(),
      _ => new LinkKind.Symbol.Member.Field()
   };

   static LinkKind.Symbol.Type KindOf(TypeDeclarationSyntax type) => type.Kind() switch
   {
      SyntaxKind.ClassDeclaration => new LinkKind.Symbol.Type.Class(),
      SyntaxKind.StructDeclaration => new LinkKind.Symbol.Type.Struct(),
      SyntaxKind.InterfaceDeclaration => new LinkKind.Symbol.Type.Interface(),
      SyntaxKind.RecordDeclaration => new LinkKind.Symbol.Type.RecordClass(),
      SyntaxKind.RecordStructDeclaration => new LinkKind.Symbol.Type.RecordStruct(),
      SyntaxKind.UnionDeclaration => new LinkKind.Symbol.Type.Union(),
      _ => throw new InvalidOperationException($"Unexpected C# type declaration {type.Kind()}.")
   };

   static string ParametersOf(MethodDeclarationSyntax method)
   {
      var generic = method.TypeParameterList is { } types
         ? $"<{string.Join(", ", types.Parameters.Select(it => it.Identifier.Text))}>"
         : "";
      var parameters = method.ParameterList.Parameters.Select(Describe);
      return $"{generic}({string.Join(", ", parameters)})";

      static string Describe(ParameterSyntax parameter)
      {
         var modifiers = string.Concat(parameter.Modifiers.Select(it => it.Text + " "));
         return $"{modifiers}{parameter.Type} {parameter.Identifier.Text}";
      }
   }

   static CompilationUnitSyntax ParseAllBranches(string source, CancellationToken cancellationToken)
   {
      var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);
      var root = tree.GetCompilationUnitRoot(cancellationToken);
      if (!root.ContainsDirectives) return root;

      // Remove only actual conditional directives, leaving all declarations and their physical lines in place.
      var directives = root.DescendantTrivia()
         .Where(it => it.Kind() is SyntaxKind.IfDirectiveTrivia or SyntaxKind.ElifDirectiveTrivia
                                or SyntaxKind.ElseDirectiveTrivia or SyntaxKind.EndIfDirectiveTrivia)
         .Select(it => new TextChange(it.Span, ""))
         .ToArray();
      if (directives.Length == 0) return root;

      var text = tree.GetText(cancellationToken).WithChanges(directives);
      return CSharpSyntaxTree.ParseText(text, cancellationToken: cancellationToken).GetCompilationUnitRoot(cancellationToken);
   }
}
