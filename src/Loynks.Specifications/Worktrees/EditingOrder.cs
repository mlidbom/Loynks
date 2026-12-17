using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Two views of the same message. Only the linked worktree gains a Cancel method, then loses it.</summary>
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
   internal bool MainRefreshRequested { get; private set; }

   public async ValueTask InitializeAsync()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();

      var main = index.ForDirectory(worktrees.Main);
      var linked = index.ForDirectory(worktrees.Linked);
      main.Changed += () => MainRefreshRequested = true;
      Initially = (await LinkIn(linked)).Text;
      MainLinks.Add((await LinkIn(main)).Text);

      Purchases = Path.Combine(worktrees.Linked, "Shop.Purchasing", "Purchases.cs");
      var original = await File.ReadAllTextAsync(Purchases);
      var edited = original.Replace("public void Save", "public void Cancel() => IsSaved = false;\n\n   public void Save", StringComparison.Ordinal);
      var methodLink = await RefreshAfter(() => File.WriteAllTextAsync(Purchases, edited), expectMethod: true);
      WithMethod = methodLink.Text;
      Method = methodLink.Resolve().Single();
      MainLinks.Add((await LinkIn(main)).Text);

      var replacement = Purchases + ".tmp";
      await File.WriteAllTextAsync(replacement, original);
      WithoutMethod = (await RefreshAfter(ReplaceFile, expectMethod: false)).Text;
      OldLinkAfterRemoval = methodLink.Resolve();
      MainLinks.Add((await LinkIn(main)).Text);

      Task ReplaceFile()
      {
         File.Move(replacement, Purchases, overwrite: true);
         return Task.CompletedTask;
      }

      async Task<ILink> RefreshAfter(Func<Task> save, bool expectMethod)
      {
         var refreshed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
         linked.Changed += OnChange;
         try
         {
            await save();
            await refreshed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            return await LinkIn(linked);
         }
         finally
         {
            linked.Changed -= OnChange;
         }

         void OnChange()
         {
            if (linked.Resolve(Message).Any() == expectMethod) refreshed.TrySetResult();
         }
      }

      static async Task<ILink> LinkIn(ILinkContext context) => (await context.FindLinksAsync(Message)).Single().Link;
   }

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
