using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public class When_a_message_gives_only_the_end_of_a_path(ShopWorktrees shop)
{
   readonly ShopWorktrees _shop = shop;
   ILinkContext Context => _shop.In(Path.Combine(_shop.Linked, "Shop.Purchasing"));
   string Purchasing => Path.Combine(_shop.Linked, "Shop.Purchasing", "Manual", "Basics.md");
   string Sales => Path.Combine(_shop.Nested, "Manual", "Basics.md");

   [XF] public async Task it_offers_every_complete_suffix_in_the_checkout_including_the_nested_repository()
   {
      const string message = @"Read MANUAL\Basics.md:3.";
      var span = (await Context.LocalLinksInAsync(message)).Single();
      message[span.Range].Must().Be(@"MANUAL\Basics.md:3");
      span.Link.Resolve().Must().ContainExactlyInAnyOrder(
      [
         new Destination(new LinkKind.File(), Purchasing, new FilePosition(3), null),
         new Destination(new LinkKind.File(), Sales, new FilePosition(3), null)
      ]);
      Context.Resolve(span.Link.Text).Must().ContainExactlyInAnyOrder(span.Link.Resolve());
   }

   [XF] public void an_incomplete_folder_segment_does_not_match() => Context.Resolve("anual/Basics.md").Must().BeEmpty();

   [XF] public void a_wrong_leading_segment_does_not_match() =>
      Context.Resolve("Wrong/Manual/Basics.md").Must().BeEmpty();

   [XF] public void an_explicit_current_directory_limits_the_result() =>
      Context.Resolve("./Manual/Basics.md").Single().FilePath.Must().Be(Purchasing);

   [XF] public void a_parent_directory_is_resolved_from_the_working_directory() =>
      Context.Resolve("../Shop.Sales/Manual/Basics.md").Single().FilePath.Must().Be(Sales);

   [XF] public void an_explicit_relative_path_cannot_escape_the_checkout() =>
      _shop.In(_shop.Nested).Resolve("../Shop.Purchasing/Manual/Basics.md").Must().BeEmpty();

   [XF] public void a_nested_checkout_does_not_see_its_parent_or_the_other_worktree() =>
      _shop.In(_shop.Nested).Resolve("Manual/Basics.md").Single().FilePath.Must().Be(Sales);
}
