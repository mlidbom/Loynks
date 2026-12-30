using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications;

/// <summary>Windows allows 32,767 characters in a path.</summary>
public abstract class When_a_text_has_more_characters_in_a_row_than_a_path_can_have(string tooLong) : IAsyncLifetime
{
   const string Root = @"C:\Shop";
   const string Terms = $@"{Root}\Terms.md";
   static readonly string Many = new('x', 40_000);

   readonly InMemorySourceIndex _index = new();
   readonly string _tooLong = tooLong;
   IReadOnlyList<IReference> _references = null!;

   // A filename that matches nothing is looked for in every folder that the text mentions.
   public async ValueTask InitializeAsync()
   {
      _index.AddFile(Terms);
      _references = await _index.ForDirectory(Root).FindLinksAsync($"See Terms.md and Missing.md.\n{_tooLong}\nSee Terms.md.");
   }

   public ValueTask DisposeAsync()
   {
      _index.Dispose();
      return ValueTask.CompletedTask;
   }

   [Fact] public void the_references_around_them_still_link() => _references.Select(it => it.Text).Must().SequenceEqual(["Terms.md", "Terms.md"]);
   [Fact] public void resolving_them_as_one_reference_finds_nothing() => _index.ForDirectory(Root).Resolve(_tooLong.Trim('"', '\'')).Must().BeEmpty();

   public class after_a_full_path_in_quotes() : When_a_text_has_more_characters_in_a_row_than_a_path_can_have($@"'C:\Elsewhere {Many}'");
   public class in_a_full_path_without_quotes() : When_a_text_has_more_characters_in_a_row_than_a_path_can_have($@"C:\Elsewhere\{Many}");
   public class in_a_path_from_a_variable() : When_a_text_has_more_characters_in_a_row_than_a_path_can_have($@"%TEMP%\{Many}");
   public class in_a_path_from_the_working_directory() : When_a_text_has_more_characters_in_a_row_than_a_path_can_have($"./{Many}");
   public class in_a_picture_written_as_base64() : When_a_text_has_more_characters_in_a_row_than_a_path_can_have($"\"/9j/4AAQSkZJRg+{Many}==\"");
   public class in_a_path_that_a_diff_names() : When_a_text_has_more_characters_in_a_row_than_a_path_can_have($"--- a/./{Many}\n+++ b/./{Many}");
}
