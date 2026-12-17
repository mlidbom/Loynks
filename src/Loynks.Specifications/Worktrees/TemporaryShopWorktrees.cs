namespace Loynks.Specifications.Worktrees;

/// <summary>A private pair of real Git worktrees for one scenario, both starting at the same commit.</summary>
sealed class TemporaryShopWorktrees : IDisposable
{
   readonly DirectoryInfo _temporary = Directory.CreateTempSubdirectory("Loynks-");

   public string Main => Path.Combine(_temporary.FullName, "Shop");
   public string Linked => Path.Combine(_temporary.FullName, "Shop-linked");
   public string OutsideBoth => Path.Combine(_temporary.FullName, "Incoming");
   public SourceIndexConfig Config => new([new(Main), new(Linked)]);

   public async Task CreateAsync()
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

   public async Task MoveMethodInLinkedWorktree()
   {
      var file = Path.Combine(Linked, "Shop.Purchasing", "Purchases.cs");
      var source = await File.ReadAllTextAsync(file);
      await File.WriteAllTextAsync(file, new string('\n', 40) + source);
   }

   public void Dispose()
   {
      // Git creates read-only objects on Windows.
      foreach (var file in _temporary.EnumerateFiles("*", SearchOption.AllDirectories))
         if (file.IsReadOnly) file.IsReadOnly = false;
      _temporary.Delete(recursive: true);
   }
}
