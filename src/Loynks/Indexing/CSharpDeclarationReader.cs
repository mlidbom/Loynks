using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Declaration = Loynks.Indexing.CSharpDeclarations.Declaration;

namespace Loynks.Indexing;

/// <summary>Reads declarations from the written C# syntax without loading a compilation.</summary>
static class CSharpDeclarationReader
{
   public static IReadOnlyList<Declaration> Read(string source, CancellationToken cancellationToken)
   {
      var declarations = new List<Declaration>();
      var root = ParseAllBranches(source, cancellationToken);
      ReadMembers(root.Members, "");
      return declarations;

      void ReadMembers(SyntaxList<MemberDeclarationSyntax> members, string prefix, int namespaceLength = 0)
      {
         foreach (var member in members)
         {
            cancellationToken.ThrowIfCancellationRequested();
            switch (member)
            {
               case BaseNamespaceDeclarationSyntax ns:
                  var qualified = ReadNamespace(ns.Name, prefix);
                  ReadMembers(ns.Members, qualified, qualified.Length - 1);
                  break;
               case ExtensionBlockDeclarationSyntax block:
                  ReadMembers(block.Members, prefix, namespaceLength);
                  break;
               case TypeDeclarationSyntax type:
                  AddType(type.Identifier, KindOf(type));
                  var typeName = prefix + type.Identifier.ValueText;
                  if (type is not UnionDeclarationSyntax && type.ParameterList != null)
                     AddConstructor(type.Identifier, typeName, type.ParameterList);
                  ReadMembers(type.Members, typeName + ".", namespaceLength);
                  break;
               case EnumDeclarationSyntax enumeration:
                  AddType(enumeration.Identifier, new LinkKind.Symbol.Type.Enum());
                  var enumPrefix = prefix + enumeration.Identifier.ValueText + ".";
                  foreach (var value in enumeration.Members)
                     Add(value.Identifier, enumPrefix, new LinkKind.Symbol.Member.EnumMember());
                  break;
               case DelegateDeclarationSyntax callback:
                  AddType(callback.Identifier, new LinkKind.Symbol.Type.Delegate());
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
               case ConstructorDeclarationSyntax constructor:
                  var owner = prefix.TrimEnd('.');
                  if (constructor.Modifiers.Any(SyntaxKind.StaticKeyword))
                     Record(constructor.Identifier, new LinkKind.Symbol.Member.StaticConstructor(),
                            SpecialMemberReferences.StaticConstructor(owner), $"static {owner}()");
                  else
                     AddConstructor(constructor.Identifier, owner, constructor.ParameterList);
                  break;
               case DestructorDeclarationSyntax finalizer:
                  Record(finalizer.TildeToken, new LinkKind.Symbol.Member.Finalizer(),
                         SpecialMemberReferences.Finalizer(prefix.TrimEnd('.')), $"{prefix}~{finalizer.Identifier.ValueText}()");
                  break;
               case IndexerDeclarationSyntax indexer:
                  Record(indexer.ThisKeyword, new LinkKind.Symbol.Member.Indexer(),
                         prefix + "this[]", $"{prefix}this[{Parameters(indexer.ParameterList)}]");
                  break;
               case OperatorDeclarationSyntax op:
                  var operation = prefix + "operator " + Checked(op.CheckedKeyword) + op.OperatorToken.Text;
                  Record(op.OperatorToken, new LinkKind.Symbol.Member.Operator(), operation, $"{operation}({Parameters(op.ParameterList)})");
                  break;
               case ConversionOperatorDeclarationSyntax conversion:
                  var direction = conversion.ImplicitOrExplicitKeyword;
                  var cast = $"{prefix}{direction.Text} operator {Checked(conversion.CheckedKeyword)}{conversion.Type}";
                  Record(direction, new LinkKind.Symbol.Member.ConversionOperator(), cast, $"{cast}({Parameters(conversion.ParameterList)})");
                  break;
            }
         }

         void AddType(SyntaxToken identifier, LinkKind.Symbol.Type kind)
         {
            var fname = prefix + identifier.ValueText;
            Record(identifier, kind, fname, fname, namespaceLength);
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
         var fname = prefix + identifier.ValueText;
         Record(identifier, kind, fname, fname + parameters);
      }

      void AddConstructor(SyntaxToken identifier, string owner, ParameterListSyntax parameters) =>
         Record(identifier, new LinkKind.Symbol.Member.Constructor(), owner + "()", $"{owner}({Parameters(parameters)})");

      void Record(SyntaxToken identifier, LinkKind kind, string fname, string signature, int namespaceLength = 0)
      {
         if (identifier.IsMissing) return;
         var start = identifier.GetLocation().GetLineSpan().StartLinePosition;
         var position = new FilePosition(start.Line + 1, start.Character + 1);
         declarations.Add(new Declaration(fname, kind, position, signature, namespaceLength));
      }
   }

   static string Checked(SyntaxToken keyword) => keyword.IsKind(SyntaxKind.CheckedKeyword) ? "checked " : "";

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
      return $"{generic}({Parameters(method.ParameterList)})";
   }

   static string Parameters(BaseParameterListSyntax list)
   {
      return string.Join(", ", list.Parameters.Select(Describe));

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
