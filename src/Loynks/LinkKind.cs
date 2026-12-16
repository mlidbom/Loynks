namespace Loynks;

// These are C# declaration kinds. Some are keywords in other languages, and Enum and Delegate
// are the kinds themselves, not suffixes on the types they describe.
#pragma warning disable CA1716, CA1711

/// <summary>
/// What a reference matches. A view can match at any level, from <see cref="Symbol"/>
/// down to a particular declaration such as <see cref="Symbol.Member.Property"/>.
/// </summary>
public closed record LinkKind
{
   /// <summary>A file, optionally at a position in it.</summary>
   public sealed record File : LinkKind;

   /// <summary>A C# namespace.</summary>
   public sealed record Namespace : LinkKind;

   /// <summary>A C# type or one of its members.</summary>
   public closed record Symbol : LinkKind
   {
      /// <summary>A declared type, including a type nested in another.</summary>
      public closed record Type : Symbol
      {
         /// <summary>A class declared without <c>record</c>.</summary>
         public sealed record Class : Type;
         /// <summary>A <c>record</c> or <c>record class</c>.</summary>
         public sealed record RecordClass : Type;
         /// <summary>A struct, including a <c>ref struct</c>.</summary>
         public sealed record Struct : Type;
         /// <summary>A <c>record struct</c>.</summary>
         public sealed record RecordStruct : Type;
         /// <summary>An interface such as <see cref="ILink"/>.</summary>
         public sealed record Interface : Type;
         /// <summary>The enum declaration containing the <see cref="LinkKind.Symbol.Member.EnumMember"/> values.</summary>
         public sealed record Enum : Type;
         /// <summary>A delegate type.</summary>
         public sealed record Delegate : Type;
         /// <summary>A type declared with <c>union</c>.</summary>
         public sealed record Union : Type;
      }

      /// <summary>A member of a type. Extension members keep their declared kind.</summary>
      public closed record Member : Symbol
      {
         /// <summary>A field, including a fixed-size buffer.</summary>
         public sealed record Field : Member;
         /// <summary>A <c>const</c> declaration.</summary>
         public sealed record Constant : Member;
         /// <summary>A named value of an enumeration.</summary>
         public sealed record EnumMember : Member;
         /// <summary>A property such as <see cref="ILink.Text"/>.</summary>
         public sealed record Property : Member;
         /// <summary>A member declared with <c>this[…]</c>.</summary>
         public sealed record Indexer : Member;
         /// <summary>An event such as <see cref="ILinkContext.Changed"/>.</summary>
         public sealed record Event : Member;
         /// <summary>A method, including an extension method.</summary>
         public sealed record Method : Member;
         /// <summary>An instance constructor, including a primary constructor.</summary>
         public sealed record Constructor : Member;
         /// <summary>A static constructor.</summary>
         public sealed record StaticConstructor : Member;
         /// <summary>A finalizer.</summary>
         public sealed record Finalizer : Member;
         /// <summary>An overloaded operator.</summary>
         public sealed record Operator : Member;
         /// <summary>An implicit or explicit conversion.</summary>
         public sealed record ConversionOperator : Member;
      }
   }
}

#pragma warning restore CA1716, CA1711
