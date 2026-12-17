using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Both Shops have the same untracked source. Only the linked Shop changes its rules.</summary>
public sealed class ChangingIgnoreRules : IAsyncLifetime
{
   const string Message = "Discounts.cs Discount Purchases.cs Shop.Purchasing.Order When.cs When";

   internal string[] Initially { get; private set; } = null!;
   internal string[] Excluded { get; private set; } = null!;
   internal string[] InMain { get; private set; } = null!;
   internal string[] Restored { get; private set; } = null!;
   internal string[] NestedExclusion { get; private set; } = null!;
   internal string[] NestedRestoration { get; private set; } = null!;
   internal string[] WithoutNestedRepository { get; private set; } = null!;
   internal string[] WithNestedRepositoryAgain { get; private set; } = null!;
   internal IReadOnlyList<Destination> WhileExcluded { get; private set; } = null!;
   internal Destination AfterRestoration { get; private set; } = null!;
   internal string DiscountFile { get; private set; } = null!;

   public async ValueTask InitializeAsync()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      await AddDiscounts(worktrees.Main);
      DiscountFile = await AddDiscounts(worktrees.Linked);
      var nested = Path.Combine(worktrees.Linked, "Shop.Sales");
      await Git.Run(nested, "init", "--quiet");
      var rules = Path.Combine(worktrees.Linked, ".gitignore");
      var original = await File.ReadAllTextAsync(rules);

      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();
      var linked = index.ForDirectory(worktrees.Linked);
      var view = new OpenMessage(linked, Message);
      var initial = await view.LinksAsync();
      Initially = TextOf(initial);
      var discount = initial.Single(it => it.Text == "Discount");

      Excluded = TextOf(await view.RefreshAfter(() => File.WriteAllText(rules, original + "/Shop.Purchasing/\n"),
         () => !linked.Resolve("Discount").Any()));
      WhileExcluded = discount.Resolve();
      InMain = TextOf(await new OpenMessage(index.ForDirectory(worktrees.Main), Message).LinksAsync());

      Restored = TextOf(await view.RefreshAfter(() => File.WriteAllText(rules, original),
         () => linked.Resolve("Discount").Any()));
      AfterRestoration = discount.Resolve().Single();

      var innerRules = Path.Combine(nested, ".gitignore");
      NestedExclusion = TextOf(await view.RefreshAfter(() => File.WriteAllText(innerRules, "When.cs\n"),
         () => !linked.Resolve("When").Any()));
      NestedRestoration = TextOf(await view.RefreshAfter(() => File.Delete(innerRules),
         () => linked.Resolve("When").Any()));

      var gitFolder = Path.Combine(nested, ".git");
      WithoutNestedRepository = TextOf(await view.RefreshAfter(() => Directory.Move(gitFolder, worktrees.OutsideBoth),
         () => !linked.Resolve("When").Any()));
      WithNestedRepositoryAgain = TextOf(await view.RefreshAfter(() => Directory.Move(worktrees.OutsideBoth, gitFolder),
         () => linked.Resolve("When").Any()));
   }

   static async Task<string> AddDiscounts(string root)
   {
      var folder = Directory.CreateDirectory(Path.Combine(root, "Shop.Purchasing", "Offers"));
      var file = Path.Combine(folder.FullName, "Discounts.cs");
      await File.WriteAllTextAsync(file, "class Discount {}");
      return file;
   }

   static string[] TextOf(ILink[] links) => links.Select(it => it.Text).ToArray();

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
