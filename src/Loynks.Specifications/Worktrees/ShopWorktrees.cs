using Xunit;

namespace Loynks.Specifications.Worktrees;

[CollectionDefinition]
public sealed class ShopsInGit : ICollectionFixture<ShopWorktrees>;

/// <summary>
/// Two copies of the Shop solution at the same commit. Both ignore Shop.Sales.
/// Only the linked worktree has a repository of its own inside Shop.Sales.
/// </summary>
public sealed class ShopWorktrees : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _worktrees = new();
   SourceIndex? _index;

   internal string Main => _worktrees.Main;
   internal string Linked => _worktrees.Linked;
   internal string Nested => Path.Combine(Linked, "Shop.Sales");

   public async ValueTask InitializeAsync()
   {
      await _worktrees.CreateAsync();
      await _worktrees.MoveMethodInLinkedWorktree();
      await CreateNestedRepository();

      _index = await SourceIndex.WatchAsync(_worktrees.Config);
      await _index.CatchUpAsync();
   }

   internal ILinkContext In(string directory) => _index!.ForDirectory(directory);

   async Task CreateNestedRepository()
   {
      await Git.Run(Nested, "init", "--quiet");
      await Git.Run(Nested, "add", "Orders.cs", "Shop.Sales.csproj");
      // Orders.cs was already tracked. Receipt.cs is ignored. When.cs is new.
      await File.WriteAllTextAsync(Path.Combine(Nested, ".gitignore"), "Orders.cs\nReceipt.cs\n");
   }

   public ValueTask DisposeAsync()
   {
      _index?.Dispose();
      _worktrees.Dispose();
      return ValueTask.CompletedTask;
   }
}
