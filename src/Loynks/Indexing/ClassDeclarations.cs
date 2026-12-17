using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Loynks.Indexing;

static class ClassDeclarations
{
   public static IEnumerable<Destination> In(string file, CancellationToken cancellationToken)
   {
      var source = File.ReadAllText(file);
      var root = ParseAllBranches(source, cancellationToken);
      foreach (var declaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
      {
         cancellationToken.ThrowIfCancellationRequested();
         var identifier = declaration.Identifier;
         if (identifier.IsMissing) continue;

         var start = identifier.GetLocation().GetLineSpan().StartLinePosition;
         yield return new Destination(new LinkKind.Symbol.Type.Class(), file,
                                      new FilePosition(start.Line + 1, start.Character + 1), QualifiedName(declaration));
      }
   }

   static string QualifiedName(ClassDeclarationSyntax declaration) =>
      string.Join('.', declaration.AncestorsAndSelf().Reverse().SelectMany(it => it switch
      {
         BaseNamespaceDeclarationSyntax ns => ns.Name.DescendantTokens()
            .Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.ValueText),
         TypeDeclarationSyntax type => [type.Identifier.ValueText],
         _ => Array.Empty<string>()
      }));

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
