namespace Loynks.Indexing;

/// <summary>How a word is written, apart from any text around it.</summary>
readonly ref struct Word(ReadOnlySpan<char> characters)
{
   readonly ReadOnlySpan<char> _characters = characters;

   public int Length => _characters.Length;

   public bool HasOnlyLetters => HasOnly(_characters, char.IsLetter);

   /// <summary>Has only lowercase letters, such as <c>once</c>.</summary>
   public bool IsLowercase => HasOnly(_characters, char.IsLower);

   /// <summary>Has a single capital, at the start, and otherwise only lowercase letters, such as <c>Order</c>.</summary>
   public bool IsCapitalized => char.IsUpper(_characters[0]) && HasOnly(_characters[1..], char.IsLower);

   /// <summary>
   /// Has only letters, and doesn't join several words as <c>orderId</c> and <c>OrderLine</c> do. <c>LICENSE</c> is a single word,
   /// and so is one in a script without capitals.
   /// </summary>
   public bool IsSingle => HasOnlyLetters && !IsCamelCaseOrPascalCase;

   bool IsCamelCaseOrPascalCase => HasAny(_characters, char.IsLower) && HasAny(_characters[1..], char.IsUpper);

   static bool HasOnly(ReadOnlySpan<char> characters, Func<char, bool> isMatch)
   {
      foreach (var character in characters)
         if (!isMatch(character)) return false;
      return true;
   }

   static bool HasAny(ReadOnlySpan<char> characters, Func<char, bool> isMatch)
   {
      foreach (var character in characters)
         if (isMatch(character)) return true;
      return false;
   }
}
