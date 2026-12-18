using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Keep the links that a view drew before the edit and click them again after the index catches up.</summary>
public sealed class MovingSave : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _worktrees = new();
   SourceIndex? _index;

   internal string Main => _worktrees.Main;
   internal string Linked => _worktrees.Linked;
   internal ILink MainLink { get; private set; } = null!;
   internal ILink LinkedLink { get; private set; } = null!;
   internal IReadOnlyList<Destination> Before { get; private set; } = null!;
   internal bool RefreshRequested { get; private set; }

   public async ValueTask InitializeAsync()
   {
      await _worktrees.CreateAsync();
      _index = await SourceIndex.WatchAsync(_worktrees.Config);
      await _index.CatchUpAsync();

      var linkedContext = _index.ForDirectory(Linked);
      MainLink = await LinkIn(_index.ForDirectory(Main));
      LinkedLink = await LinkIn(linkedContext);
      Before = [MainLink.Resolve().Single(), LinkedLink.Resolve().Single()];

      linkedContext.Changed += () => RefreshRequested = true;
      await _worktrees.MoveMethodInLinkedWorktree();
      await _index.CatchUpAsync();

      static async Task<ILink> LinkIn(ILinkContext context) =>
         (await context.LocalLinksInAsync("Shop.Purchasing.Order.Save")).Single().Link;
   }

   public ValueTask DisposeAsync()
   {
      _index?.Dispose();
      _worktrees.Dispose();
      return ValueTask.CompletedTask;
   }
}
