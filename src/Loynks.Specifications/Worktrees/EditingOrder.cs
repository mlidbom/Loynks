using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Two views of the same message. Only the linked worktree gains <c>Order.Cancel</c>, then loses it.</summary>
public sealed class EditingOrder : IAsyncLifetime
{
   const string Message = "Order.Cancel";

   internal string Purchases { get; private set; } = null!;
   internal string Initially { get; private set; } = null!;
   internal string WithMethod { get; private set; } = null!;
   internal Destination Method { get; private set; } = null!;
   internal string WithoutMethod { get; private set; } = null!;
   internal IReadOnlyList<Destination> OldLinkAfterRemoval { get; private set; } = null!;
   internal List<string> MainLinks { get; } = [];
   internal IReference InMainWithMethod { get; private set; } = null!;
   internal bool MainRefreshRequested { get; private set; }

   public async ValueTask InitializeAsync()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();

      var mainContext = index.ForDirectory(worktrees.Main);
      var linkedContext = index.ForDirectory(worktrees.Linked);
      var main = new OpenMessage(mainContext, Message);
      var linked = new OpenMessage(linkedContext, Message);
      mainContext.Changed += () => MainRefreshRequested = true;
      Initially = (await linked.LinksAsync()).Single().Text;
      MainLinks.Add((await main.LinksAsync()).Single().Text);

      Purchases = Path.Combine(worktrees.Linked, "Shop.Purchasing", "Purchases.cs");
      var original = await File.ReadAllTextAsync(Purchases);
      var edited = original.Replace("public void Save", "public void Cancel() => IsSaved = false;\n\n   public void Save", StringComparison.Ordinal);
      var withMethod = await linked.RefreshAfter(() => File.WriteAllText(Purchases, edited), () => linkedContext.Resolve(Message).Any());
      var methodLink = withMethod.Single();
      WithMethod = methodLink.Text;
      InMainWithMethod = (await mainContext.FindLinksAsync(Message)).Single();
      Method = methodLink.Resolve().Single();
      MainLinks.Add((await main.LinksAsync()).Single().Text);

      var replacement = Purchases + ".tmp";
      await File.WriteAllTextAsync(replacement, original);
      var withoutMethod = await linked.RefreshAfter(() => File.Move(replacement, Purchases, overwrite: true),
                                                   () => !linkedContext.Resolve(Message).Any());
      WithoutMethod = withoutMethod.Single().Text;
      OldLinkAfterRemoval = methodLink.Resolve();
      MainLinks.Add((await main.LinksAsync()).Single().Text);
   }

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
