using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Loynks.Indexing;

static class CSharpDeclarations
{
   public static IEnumerable<DeclaredSymbol> In(string file, CancellationToken cancellationToken)
   {
      var source = File.ReadAllText(file);
      var root = ParseAllBranches(source, cancellationToken);
      var symbols = new List<DeclaredSymbol>();
      Read(root.Members, "");
      return symbols;

      void Read(SyntaxList<MemberDeclarationSyntax> members, string prefix)
      {
         foreach (var member in members)
         {
            cancellationToken.ThrowIfCancellationRequested();
            switch (member)
            {
               case BaseNamespaceDeclarationSyntax ns:
                  Read(ns.Members, prefix + NamespaceOf(ns) + ".");
                  break;
               case ExtensionBlockDeclarationSyntax block:
                  Read(block.Members, prefix);
                  break;
               case TypeDeclarationSyntax type:
                  if (type is ClassDeclarationSyntax)
                     Add(type.Identifier, prefix, new LinkKind.Symbol.Type.Class());
                  Read(type.Members, prefix + type.Identifier.ValueText + ".");
                  break;
               case MethodDeclarationSyntax method:
                  Add(method.Identifier, prefix, new LinkKind.Symbol.Member.Method(), ParametersOf(method));
                  break;
               case PropertyDeclarationSyntax property:
                  Add(property.Identifier, prefix, new LinkKind.Symbol.Member.Property());
                  break;
            }
         }
      }

      void Add(SyntaxToken identifier, string prefix, LinkKind kind, string parameters = "")
      {
         if (identifier.IsMissing) return;
         var fname = prefix + identifier.ValueText;
         var start = identifier.GetLocation().GetLineSpan().StartLinePosition;
         var position = new FilePosition(start.Line + 1, start.Character + 1);
         symbols.Add(new DeclaredSymbol(fname, new Destination(kind, file, position, fname + parameters)));
      }
   }

   static string NamespaceOf(BaseNamespaceDeclarationSyntax ns) =>
      string.Join('.', ns.Name.DescendantTokens().Where(it => it.IsKind(SyntaxKind.IdentifierToken)).Select(it => it.ValueText));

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
