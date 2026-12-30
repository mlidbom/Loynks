using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications;

public abstract class When_a_text_has_a_diff : IAsyncLifetime
{
   const string Root = @"C:\Shop";
   const string Linked = @"C:\Shop-linked";

   readonly InMemorySourceIndex _index = new();
   readonly string _text;
   IReadOnlyList<IReference> _references = null!;

   protected When_a_text_has_a_diff(string text)
   {
      _text = text;
      _index.AddRepository(Root, Linked);
      _index.AddType("Shop.Sales.Order", $@"{Root}\src\Sales\Order.cs", line: 3);
      foreach (var path in (string[])["Terms.md", @"src\Sales\Terms.md", @"src\Purchasing\Terms.md", @"src\Sales Docs\Return Policy.md", "LICENSE", @"a\Basket.cs", "Café.md"])
         _index.AddFile($@"{Root}\{path}");
      foreach (var path in (string[])["Terms.md", @"src\Sales\Terms.md", @"src\Sales\Refund.cs"])
         _index.AddFile($@"{Linked}\{path}");
   }

   public virtual async ValueTask InitializeAsync() => _references = await _index.ForDirectory(Root).FindLinksAsync(_text);

   IEnumerable<string> LinkedTexts => _references.Select(it => _text[it.Range]);
   IEnumerable<LinkSpan> LocalLinks => _references.SelectMany(it => it.LocalLinks);
   IEnumerable<string> LocalFiles => LocalLinks.SelectMany(it => it.Link.Resolve()).Select(it => it.FilePath);
   static IEnumerable<string> FilesOf(IReference reference) => reference.ResolveAll().SelectMany(it => it.Destinations).Select(it => it.FilePath);

   public ValueTask DisposeAsync()
   {
      _index.Dispose();
      return ValueTask.CompletedTask;
   }

   public class of_a_changed_file() : When_a_text_has_a_diff(
      """
      diff --git a/src/Sales/Order.cs b/src/Sales/Order.cs
      index 3f1c2aa..9b0d4e1 100644
      --- a/src/Sales/Order.cs
      +++ b/src/Sales/Order.cs
      @@ -3 +3 @@
      -class Order;
      +sealed class Order;
      """)
   {
      [XF] public void each_path_links_without_the_letter_before_it_as_do_the_symbols_in_the_code() =>
         LinkedTexts.Must().SequenceEqual([.. Enumerable.Repeat("src/Sales/Order.cs", 4), "Order", "Order"]);

      [XF] public void each_path_is_a_link_to_a_file_alone() =>
         _references.Take(4).Must(it => it.All(reference => reference.Kinds.Single() is LinkKind.File));

      [XF] public void each_path_opens_the_file_as_a_whole() =>
         LocalLinks.Take(4).SelectMany(it => it.Link.Resolve()).Distinct().Single()
                   .Must().Be(new Destination(new LinkKind.File(), $@"{Root}\src\Sales\Order.cs", null, null));
   }

   public class of_a_file_at_the_root_whose_name_others_have_too() : When_a_text_has_a_diff("--- a/Terms.md\n+++ b/Terms.md\n")
   {
      [XF] public void only_the_file_at_the_root_is_offered() => LocalFiles.Distinct().Must().SequenceEqual([$@"{Root}\Terms.md"]);

      [XF] public void in_the_other_worktree_too_only_the_file_at_the_root_is_offered() =>
         FilesOf(_references[0]).Must().ContainExactlyInAnyOrder([$@"{Root}\Terms.md", $@"{Linked}\Terms.md"]);

      public class after_that_file_is_deleted : of_a_file_at_the_root_whose_name_others_have_too
      {
         public override async ValueTask InitializeAsync()
         {
            await base.InitializeAsync();
            _index.RemoveFile($@"{Root}\Terms.md");
         }

         [XF] public void the_same_links_offer_the_others() =>
            LocalFiles.Distinct().Must().ContainExactlyInAnyOrder([$@"{Root}\src\Sales\Terms.md", $@"{Root}\src\Purchasing\Terms.md"]);
      }
   }

   public class with_a_path_that_starts_below_the_root() : When_a_text_has_a_diff("--- a/Sales/Terms.md\n+++ b/Sales/Terms.md\n")
   {
      [XF] public void the_file_whose_path_ends_that_way_is_offered() => LocalFiles.Distinct().Must().SequenceEqual([$@"{Root}\src\Sales\Terms.md"]);
   }

   public class of_a_file_that_only_another_worktree_has() : When_a_text_has_a_diff("--- a/src/Sales/Refund.cs\n+++ b/src/Sales/Refund.cs\n")
   {
      [XF] public void nothing_links_locally_not_even_the_namespace_with_the_name_of_a_folder() => LocalLinks.Must().BeEmpty();
      [XF] public void the_paths_link() => LinkedTexts.Must().SequenceEqual(["src/Sales/Refund.cs", "src/Sales/Refund.cs"]);
      [XF] public void the_file_in_the_other_worktree_is_offered() => FilesOf(_references[0]).Must().SequenceEqual([$@"{Linked}\src\Sales\Refund.cs"]);
   }

   public class of_a_file_that_no_longer_exists() : When_a_text_has_a_diff("diff --git a/Sales/Old.cs b/Sales/Old.cs\n--- a/Sales/Old.cs\n+++ /dev/null\n")
   {
      [XF] public void nothing_links() => LinkedTexts.Must().BeEmpty();
   }

   public class of_an_added_file() : When_a_text_has_a_diff("--- /dev/null\n+++ b/src/Sales/Order.cs\n")
   {
      [XF] public void its_path_links() => LinkedTexts.Must().SequenceEqual(["src/Sales/Order.cs"]);
   }

   public class of_a_renamed_file() : When_a_text_has_a_diff("diff --git a/src/Sales/Old.cs b/src/Sales/Order.cs\nrename from src/Sales/Old.cs\nrename to src/Sales/Order.cs\n")
   {
      [XF] public void the_new_path_links_on_both_lines_that_have_it() =>
         LinkedTexts.Where(it => it.Contains('/', StringComparison.Ordinal)).Must().SequenceEqual(["src/Sales/Order.cs", "src/Sales/Order.cs"]);
   }

   public class of_a_file_with_spaces_in_its_path() : When_a_text_has_a_diff(
      "diff --git a/src/Sales Docs/Return Policy.md b/src/Sales Docs/Return Policy.md\n--- a/src/Sales Docs/Return Policy.md\t\n+++ b/src/Sales Docs/Return Policy.md\t\n")
   {
      [XF] public void each_path_links_as_a_whole() => LinkedTexts.Must().SequenceEqual(Enumerable.Repeat("src/Sales Docs/Return Policy.md", 4));
   }

   public class of_a_file_whose_path_git_writes_in_quotes() : When_a_text_has_a_diff(
      """
      diff --git "a/Caf\303\251.md" "b/Caf\303\251.md"
      --- "a/Caf\303\251.md"
      +++ "b/Caf\303\251.md"
      """)
   {
      [XF] public void each_path_links_as_it_is_written_without_the_quotes() => LinkedTexts.Must().SequenceEqual(Enumerable.Repeat(@"Caf\303\251.md", 4));
      [XF] public void each_path_opens_the_file() => LocalFiles.Distinct().Must().SequenceEqual([$@"{Root}\Café.md"]);
      [XF] public void across_the_worktrees_too_it_leads_to_the_file() => FilesOf(_references[0]).Must().SequenceEqual([$@"{Root}\Café.md"]);
   }

   public class of_a_file_renamed_to_one_whose_path_git_writes_in_quotes() : When_a_text_has_a_diff(
      """
      diff --git a/Terms.md "b/Caf\303\251.md"
      """)
   {
      [XF] public void both_paths_link() => LinkedTexts.Must().SequenceEqual(["Terms.md", @"Caf\303\251.md"]);
   }

   public class of_a_file_whose_path_has_quotes_but_no_escape_sequences() : When_a_text_has_a_diff(
      """
      --- "a/src/Sales Docs/Return Policy.md"
      +++ "b/src\Sales Docs\Return Policy.md"
      """)
   {
      [XF] public void both_paths_link() => LocalFiles.Must().SequenceEqual(Enumerable.Repeat($@"{Root}\src\Sales Docs\Return Policy.md", 2));
   }

   public class with_the_time_after_each_path_and_the_line_breaks_of_Windows() : When_a_text_has_a_diff(
      "--- a/src/Sales/Order.cs\t2026-12-30 20:00:00\r\n+++ b/src/Sales/Order.cs\t2026-12-30 20:01:00\r\n@@ -1 +1 @@\r\n")
   {
      [XF] public void only_the_paths_link() => LinkedTexts.Must().SequenceEqual(["src/Sales/Order.cs", "src/Sales/Order.cs"]);
   }

   public class that_is_indented() : When_a_text_has_a_diff("1. The change:\n   --- a/src/Sales/Order.cs\n   +++ b/src/Sales/Order.cs\n")
   {
      [XF] public void the_paths_link() => LinkedTexts.Must().SequenceEqual(["src/Sales/Order.cs", "src/Sales/Order.cs"]);
   }

   public class of_a_file_named_by_a_single_word_that_the_sname_filter_excludes : When_a_text_has_a_diff
   {
      public of_a_file_named_by_a_single_word_that_the_sname_filter_excludes() : base("--- a/LICENSE\n+++ b/LICENSE\nLICENSE") =>
         _index.SnameFilter = new SnameFilterConfig { ExcludeSingleWordFiles = true, MinimumWordLength = 10 };

      [XF] public void only_the_paths_link() => _references.Select(it => it.Range.Start.Value).Must().SequenceEqual([6, 20]);
      [XF] public void each_path_opens_the_file() => LocalFiles.Must().SequenceEqual([$@"{Root}\LICENSE", $@"{Root}\LICENSE"]);
   }

   public class without_prefixes_of_a_file_in_a_folder_named_a() : When_a_text_has_a_diff("--- a/Basket.cs\n+++ a/Basket.cs\n")
   {
      [XF] public void the_paths_link_with_the_folder() => LinkedTexts.Must().SequenceEqual(["a/Basket.cs", "a/Basket.cs"]);
   }

   public class and_the_same_path_in_prose() : When_a_text_has_a_diff("--- a/src/Sales/Order.cs\n+++ b/src/Sales/Order.cs\n\nSee b/src/Sales/Terms.md.")
   {
      [XF] public void the_path_in_prose_does_not_link() => LinkedTexts.Must(it => !it.Contains("src/Sales/Terms.md"));
   }

   public class of_several_files() : When_a_text_has_a_diff(
      "Order changed:\n--- a/src/Sales/Order.cs\n+++ b/src/Sales/Order.cs\n@@ -3 +3 @@\n+Order\n--- a/Terms.md\n+++ b/Terms.md\n@@ -1 +1 @@\n+See Order.\n")
   {
      [XF] public void everything_links_in_the_order_of_the_text() =>
         LinkedTexts.Must().SequenceEqual(["Order", "src/Sales/Order.cs", "src/Sales/Order.cs", "Order", "Terms.md", "Terms.md", "Order"]);
   }
}
