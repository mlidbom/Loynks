using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_a_worktree_belongs_to_a_bare_repository
{
   [XF] public async Task its_files_follow_its_ignore_rules_and_the_folder_around_it_is_an_ordinary_one()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateMainAsync();
      // The bare repository is the .git of a folder that only holds worktrees.
      await Git.Run(shop.Main, "clone", "--quiet", "--bare", ".", Path.Combine(shop.Linked, ".git"));
      var trunk = Path.Combine(shop.Linked, "trunk");
      await Git.Run(shop.Linked, "worktree", "add", "--quiet", "--detach", trunk);
      Directory.CreateDirectory(Path.Combine(trunk, "Shop.Sales"));
      await File.WriteAllTextAsync(Path.Combine(trunk, "Shop.Sales", "Ignored.cs"), "class Ignored {}");
      var beside = Path.Combine(shop.Linked, "Beside.cs");
      await File.WriteAllTextAsync(beside, "class Beside {}");

      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      index.GetDiagnostics().Must().BeEmpty();
      index.ForDirectory(trunk).Resolve("Order.Save").Single().FilePath.Must().Be(Path.Combine(trunk, "Shop.Purchasing", "Purchases.cs"));
      index.ForDirectory(trunk).Resolve("Ignored").Must().BeEmpty();
      index.ForDirectory(shop.Linked).Resolve("Beside").Single().FilePath.Must().Be(beside);
   }
}
