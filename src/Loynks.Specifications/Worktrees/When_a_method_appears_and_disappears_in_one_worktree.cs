using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_a_method_appears_and_disappears_in_one_worktree(EditingOrder edit) : IClassFixture<EditingOrder>
{
   readonly EditingOrder _edit = edit;

   [XF] public void initially_only_the_class_links() => _edit.Initially.Must().Be("Order");

   [XF] public void after_saving_the_new_method_the_entire_reference_links() =>
      _edit.WithMethod.Must().Be("Order.Cancel");

   [XF] public void the_method_opens_in_the_edited_file() =>
      _edit.Method.Must().Be(new Destination(new LinkKind.Symbol.Member.Method(), _edit.Purchases,
         new FilePosition(7, 16), "Shop.Purchasing.Order.Cancel()"));

   [XF] public void after_replacing_the_file_with_the_original_only_the_class_links_again() =>
      _edit.WithoutMethod.Must().Be("Order");

   [XF] public void the_old_method_link_loses_its_destination() => _edit.OldLinkAfterRemoval.Must().BeEmpty();

   [XF] public void only_the_class_ever_links_in_the_other_worktree() =>
      _edit.MainLinks.Must().SequenceEqual(["Order", "Order", "Order"]);

   [XF] public void the_main_worktree_saw_the_whole_reference_elsewhere() =>
      _edit.InMainWithMethod.Text.Must().Be("Order.Cancel");

   [XF] public void the_other_worktree_can_refresh_its_global_match() => _edit.MainRefreshRequested.Must().BeTrue();
}
