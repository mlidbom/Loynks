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
   readonly DirectoryInfo _temporary = Directory.CreateTempSubdirectory("Loynks-");
   SourceIndex? _index;

   internal string Main => Path.Combine(_temporary.FullName, "Shop");
   internal string Linked => Path.Combine(_temporary.FullName, "Shop-linked");
   internal string Nested => Path.Combine(Linked, "Shop.Sales");

   public async ValueTask InitializeAsync()
   {
      await CreateWorktrees();
      await MoveMethodInLinkedWorktree();
      await CreateNestedRepository();

      _index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(Main), new(Linked)]));
      await _index.CatchUpAsync();
   }

   internal ILinkContext In(string directory) => _index!.ForDirectory(directory);

   async Task CreateWorktrees()
   {
      var files = await Git.Run(IndexedShop.Folder, "ls-files", "-z", "--", ".");
      var paths = files.Split('\0', StringSplitOptions.RemoveEmptyEntries);
      foreach (var path in paths) CopyTo(Main, path);

      await File.WriteAllTextAsync(Path.Combine(Main, ".gitignore"), "/Shop.Sales/\n");
      await Git.Run(Main, "init", "--quiet");
      await Git.Run(Main, "add", ".");
      await Git.Run(Main, "-c", "user.name=Shop", "-c", "user.email=shop@example.invalid",
                    "commit", "--quiet", "-m", "Set up Shop", "-m", "Leave Shop.Sales to its own repository.");
      await Git.Run(Main, "worktree", "add", "--quiet", "--detach", Linked);

      foreach (var path in paths.Where(it => it.StartsWith("Shop.Sales/", StringComparison.Ordinal)))
         CopyTo(Linked, path);

      static void CopyTo(string worktree, string path)
      {
         var target = Path.Combine(worktree, path);
         Directory.CreateDirectory(Path.GetDirectoryName(target)!);
         File.Copy(IndexedShop.File(path), target);
      }
   }

   async Task MoveMethodInLinkedWorktree()
   {
      var file = Path.Combine(Linked, "Shop.Purchasing", "Purchases.cs");
      var source = await File.ReadAllTextAsync(file);
      await File.WriteAllTextAsync(file, new string('\n', 40) + source);
   }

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
      // Git creates read-only objects on Windows.
      foreach (var file in _temporary.EnumerateFiles("*", SearchOption.AllDirectories))
         if (file.IsReadOnly) file.IsReadOnly = false;
      _temporary.Delete(recursive: true);
      return ValueTask.CompletedTask;
   }
}
