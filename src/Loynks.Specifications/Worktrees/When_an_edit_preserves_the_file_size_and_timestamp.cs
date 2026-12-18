using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_an_edit_preserves_the_file_size_and_timestamp : IAsyncLifetime
{
   FilePosition? _position;

   public async ValueTask InitializeAsync()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();
      var links = await index.ForDirectory(worktrees.Linked).LocalLinksInAsync("Shop.Purchasing.Order.Save");
      var original = links.Single().Link;

      var path = Path.Combine(worktrees.Linked, "Shop.Purchasing", "Purchases.cs");
      var timestamp = File.GetLastWriteTimeUtc(path);
      var source = await File.ReadAllTextAsync(path);
      // Exchange one space of indentation for a newline.
      await File.WriteAllTextAsync(path, source.Replace("   public void Save", "\n  public void Save", StringComparison.Ordinal));
      File.SetLastWriteTimeUtc(path, timestamp);

      await index.CatchUpAsync();
      _position = original.Resolve().Single().Position;
   }

   [XF] public void the_original_link_follows_the_method_to_its_new_line_and_column() =>
      _position.Must().Be(new FilePosition(8, 15));

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
