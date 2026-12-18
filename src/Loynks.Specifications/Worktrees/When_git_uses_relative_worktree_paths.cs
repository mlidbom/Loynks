using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_git_uses_relative_worktree_paths
{
   [XF] public async Task a_case_only_rename_keeps_tracked_files_inside_an_ignored_directory_visible()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateMainAsync();
      await Git.Run(shop.Main, "worktree", "add", "--quiet", "--detach", "--relative-paths", shop.Linked);
      var renamed = Path.Combine(shop.Linked, "SHOP.PURCHASING");
      Directory.Move(Path.Combine(shop.Linked, "Shop.Purchasing"), shop.OutsideBoth);
      Directory.Move(shop.OutsideBoth, renamed);
      await File.AppendAllTextAsync(Path.Combine(shop.Linked, ".gitignore"), "/SHOP.PURCHASING/\n");

      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      index.ForDirectory(shop.Linked).Resolve("Order.Save").Single().FilePath.Must().Be(Path.Combine(renamed, "Purchases.cs"));
   }

   [XF] public async Task a_scan_starting_inside_each_checkout_respects_its_own_index_and_ignore_rules()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateMainAsync();
      await Git.Run(shop.Main, "worktree", "add", "--quiet", "--detach", "--relative-paths", shop.Linked);
      await shop.MoveMethodInLinkedWorktree();
      var main = Path.Combine(shop.Main, "Shop.Purchasing");
      var linked = Path.Combine(shop.Linked, "Shop.Purchasing");
      var extra = Path.Combine(linked, "Ångström.cs");
      await File.WriteAllTextAsync(extra, "class Measured {}");
      await Git.Run(shop.Linked, "add", "Shop.Purchasing/Ångström.cs");
      await File.WriteAllTextAsync(Path.Combine(main, "Ångström.cs"), "class Untracked {}");
      foreach (var root in new[] { shop.Main, shop.Linked })
         await File.AppendAllTextAsync(Path.Combine(root, ".gitignore"), "/Shop.Purchasing/\n");

      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(main), new(linked)]));
      await index.CatchUpAsync();
      index.ForDirectory(main).Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(7, 16));
      index.ForDirectory(linked).Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(47, 16));
      index.ForDirectory(linked).Resolve("Measured").Single().FilePath.Must().Be(extra);
      index.ForDirectory(main).Resolve("Untracked").Must().BeEmpty();
      index.GetDiagnostics().Must().BeEmpty();
   }
}
