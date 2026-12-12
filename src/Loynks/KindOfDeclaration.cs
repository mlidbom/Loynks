namespace Loynks;

/// <summary>What a C# declaration declares, as C# calls it: a class, a record, a method… And whether that is a type or a member of one.</summary>
public sealed class KindOfDeclaration
{
   KindOfDeclaration(string name, bool isAType)
   {
      Name = name;
      IsAType = isAType;
   }

   public static KindOfDeclaration Class { get; } = new("class", isAType: true);
   public static KindOfDeclaration Struct { get; } = new("struct", isAType: true);
   public static KindOfDeclaration Interface { get; } = new("interface", isAType: true);
   public static KindOfDeclaration Record { get; } = new("record", isAType: true);
   public static KindOfDeclaration RecordStruct { get; } = new("record struct", isAType: true);
   public static KindOfDeclaration Enum { get; } = new("enum", isAType: true);
   public static KindOfDeclaration Delegate { get; } = new("delegate", isAType: true);
   public static KindOfDeclaration Method { get; } = new("method", isAType: false);
   public static KindOfDeclaration Property { get; } = new("property", isAType: false);
   public static KindOfDeclaration Field { get; } = new("field", isAType: false);
   public static KindOfDeclaration Event { get; } = new("event", isAType: false);
   public static KindOfDeclaration EnumMember { get; } = new("enum member", isAType: false);

   /// <summary>As C# calls it: <c>class</c>, <c>method</c>…</summary>
   public string Name { get; }

   public bool IsAType { get; }

   public override string ToString() => Name;
}
