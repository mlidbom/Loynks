using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_a_method_moves_in_one_worktree(MovingSave move) : IClassFixture<MovingSave>
{
   readonly MovingSave _move = move;

   [XF] public void both_links_started_on_line_7_in_their_own_files() =>
      _move.Before.Must().SequenceEqual([SaveIn(_move.Main, 7), SaveIn(_move.Linked, 7)]);

   [XF] public void the_original_link_in_the_edited_worktree_follows_the_method_to_line_47() =>
      _move.LinkedLink.Resolve().Single().Must().Be(SaveIn(_move.Linked, 47));

   [XF] public void the_original_link_in_the_other_worktree_still_leads_to_its_own_line_7() =>
      _move.MainLink.Resolve().Single().Must().Be(SaveIn(_move.Main, 7));

   [XF] public void a_change_of_line_alone_does_not_ask_the_view_to_redraw() =>
      _move.RefreshRequested.Must().BeFalse();

   static Destination SaveIn(string worktree, int line) =>
      new(new LinkKind.Symbol.Member.Method(), Path.Combine(worktree, "Shop.Purchasing", "Purchases.cs"),
          new FilePosition(line, 16), "Shop.Purchasing.Order.Save()");
}
