using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public class When_a_path_starts_with_a_shell_variable(ShopWorktrees shop)
{
   readonly ShopWorktrees _shop = shop;
   const string Unknown = "$loynks_spec_unset";

   [XF] public async Task braces_and_the_original_case_remain_in_the_clickable_text()
   {
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(_shop.Linked)]));
      await index.CatchUpAsync();
      var context = index.ForAbsolutePaths(new Dictionary<string, string> { ["HOME"] = _shop.Nested });
      const string text = "${home}/Orders.cs:4 $HOME/Orders.cs:4";
      var links = await context.LocalLinksInAsync(text);
      links.Select(it => text[it.Range]).Must().SequenceEqual(["${home}/Orders.cs:4", "$HOME/Orders.cs:4"]);
      foreach (var span in links)
      {
         var expected = new Destination(new LinkKind.File(), Path.Combine(_shop.Nested, "Orders.cs"), new FilePosition(4), null);
         span.Link.Resolve().Single().Must().Be(expected);
         context.Resolve(span.Link.Text).Single().Must().Be(expected);
      }
   }

   [XF] public async Task an_unknown_variable_leaves_all_matching_paths_in_the_checkout()
   {
      var context = _shop.In(_shop.Linked);
      const string path = Unknown + "/Manual/Basics.md";
      var link = (await context.LocalLinksInAsync(path)).Single().Link;
      link.Text.Must().Be(path);
      link.Resolve().Must().ContainExactlyInAnyOrder(context.Resolve("Manual/Basics.md"));
      context.Resolve(path).Count.Must().Be(2);
   }

   [XF] public void an_unknown_variable_can_only_lead_to_files() =>
      _shop.In(_shop.Linked).Resolve(Unknown + "/Order").Must().BeEmpty();

   [XF] public void an_unknown_variable_cannot_reach_the_outer_checkout() =>
      _shop.In(_shop.Nested).Resolve(Unknown + "/Purchases.cs").Must().BeEmpty();

   [XF] public async Task a_known_variable_cannot_fall_back_to_another_folder()
   {
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(_shop.Linked)]));
      var context = index.ForDirectory(_shop.Linked, new Dictionary<string, string> { ["repo"] = _shop.Nested });
      context.Resolve("$repo/Purchases.cs");
      await index.CatchUpAsync();
      context.Resolve("$repo/Purchases.cs").Must().BeEmpty();
   }
}
