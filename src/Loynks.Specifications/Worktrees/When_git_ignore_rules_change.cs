using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_git_ignore_rules_change(ChangingIgnoreRules rules) : IClassFixture<ChangingIgnoreRules>
{
   readonly ChangingIgnoreRules _rules = rules;
   static readonly string[] AllLinks = ["Discounts.cs", "Discount", "Purchases.cs", "Shop.Purchasing.Order", "When.cs", "When"];

   [XF] public void initially_the_new_tracked_and_nested_files_all_link() => _rules.Initially.Must().SequenceEqual(AllLinks);

   [XF] public void excluding_purchasing_hides_untracked_files_but_keeps_tracked_and_nested_links() =>
      _rules.Excluded.Must().SequenceEqual(["Purchases.cs", "Shop.Purchasing.Order", "When.cs", "When"]);

   [XF] public void the_saved_link_loses_its_destination_while_ignored() => _rules.WhileExcluded.Must().BeEmpty();

   [XF] public void the_other_worktree_keeps_its_own_untracked_and_tracked_files() =>
      _rules.InMain.Must().SequenceEqual(["Discounts.cs", "Discount", "Purchases.cs", "Shop.Purchasing.Order"]);

   [XF] public void restoring_the_rules_restores_the_links_without_touching_the_source() =>
      _rules.Restored.Must().SequenceEqual(AllLinks);

   [XF] public void the_original_link_resolves_again_in_its_own_worktree() =>
      _rules.AfterRestoration.FilePath.Must().Be(_rules.DiscountFile);

   [XF] public void adding_ignore_rules_in_the_nested_repository_removes_only_its_matches() =>
      _rules.NestedExclusion.Must().SequenceEqual(["Discounts.cs", "Discount", "Purchases.cs", "Shop.Purchasing.Order"]);

   [XF] public void deleting_the_nested_rules_restores_its_links_in_the_outer_view() =>
      _rules.NestedRestoration.Must().SequenceEqual(AllLinks);

   [XF] public void a_folder_that_ceases_to_be_a_repository_is_ignored_by_its_parent_again() =>
      _rules.WithoutNestedRepository.Must().SequenceEqual(["Discounts.cs", "Discount", "Purchases.cs", "Shop.Purchasing.Order"]);

   [XF] public void an_ignored_folder_that_becomes_a_repository_is_discovered() =>
      _rules.WithNestedRepositoryAgain.Must().SequenceEqual(AllLinks);
}
