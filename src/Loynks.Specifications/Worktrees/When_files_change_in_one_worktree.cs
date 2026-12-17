using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_files_change_in_one_worktree(ChangingShopFiles changes) : IClassFixture<ChangingShopFiles>
{
   readonly ChangingShopFiles _changes = changes;

   [XF] public void initially_nothing_links() => _changes.Initially.Must().BeEmpty();

   [XF] public void the_new_file_and_class_link_before_staging() =>
      _changes.AfterCreation.Links.Must().SequenceEqual(["Refunds.cs", "Refund"]);

   [XF] public void the_file_link_opens_the_new_file() =>
      _changes.AfterCreation.File.Single().Must().Be(new Destination(new LinkKind.File(), _changes.Refunds, null, null));

   [XF] public void the_class_link_opens_its_declaration() => _changes.AfterCreation.Class.Single().Must().Be(RefundIn(_changes.Refunds));

   [XF] public void renaming_replaces_only_the_file_reference_in_the_message() =>
      _changes.AfterRename.Links.Must().SequenceEqual(["Returns.cs", "Refund"]);

   [XF] public void the_new_file_link_opens_the_renamed_file() =>
      _changes.AfterRename.File.Single().Must().Be(new Destination(new LinkKind.File(), _changes.Returns, null, null));

   [XF] public void the_original_file_link_no_longer_resolves() => _changes.OldFileAfterRename.Must().BeEmpty();

   [XF] public void the_original_class_link_follows_the_rename() =>
      _changes.AfterRename.Class.Single().Must().Be(RefundIn(_changes.Returns));

   [XF] public void a_case_only_rename_keeps_one_file_at_its_current_spelling() =>
      _changes.AfterChangingCase.File.Select(it => it.FilePath).Must().SequenceEqual([_changes.Recased]);

   [XF] public void a_case_only_rename_keeps_one_class_at_its_current_path() =>
      _changes.AfterChangingCase.Class.Must().SequenceEqual([RefundIn(_changes.Recased)]);

   [XF] public void deleting_the_file_removes_both_links_from_the_message() => _changes.AfterDeletion.Links.Must().BeEmpty();
   [XF] public void the_saved_file_link_loses_its_destination() => _changes.AfterDeletion.File.Must().BeEmpty();
   [XF] public void the_saved_class_link_loses_its_destination() => _changes.AfterDeletion.Class.Must().BeEmpty();

   [XF] public void a_new_markdown_file_also_links() =>
      _changes.NewMarkdown.Must().Be(new Destination(new LinkKind.File(), _changes.Markdown, null, null));

   [XF] public void moving_it_to_a_git_ignored_path_leaves_neither_spelling_linked() =>
      _changes.MovedToIgnoredPath.Must().BeEmpty();

   [XF] public void none_of_the_references_link_in_the_other_worktree() => _changes.LinksInMain.Must().BeEmpty();

   static Destination RefundIn(string file) =>
      new(new LinkKind.Symbol.Type.Class(), file, new FilePosition(2, 14), "Shop.Purchasing.Refund");
}
