using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_git_writes_a_diff : IAsyncLifetime
{
   const string WithSpaces = "Shop Docs/Return Policy.md";
   const string WithLettersOutsideAscii = "Shop Docs/Café 今日🛒.md";

   readonly TemporaryShopWorktrees _worktrees = new();
   SourceIndex _index = null!;

   public async ValueTask InitializeAsync()
   {
      await _worktrees.CreateAsync();
      foreach (var path in (string[])[WithSpaces, WithLettersOutsideAscii])
         await File.WriteAllTextAsync(FileAt(path), "Changed\n");
      await Git.Run(_worktrees.Main, "add", "--intent-to-add", ".");
      _index = await SourceIndex.WatchAsync(_worktrees.Config);
      await _index.CatchUpAsync();
   }

   [XF] public async Task with_its_default_settings_every_path_leads_to_its_file() => await MustLinkEveryPathIn(await Git.Run(_worktrees.Main, "diff"));

   [XF] public async Task without_escaping_letters_every_path_leads_to_its_file() =>
      await MustLinkEveryPathIn(await Git.Run(_worktrees.Main, "-c", "core.quotePath=false", "diff"));

   async Task MustLinkEveryPathIn(string diff)
   {
      var links = await _index.ForDirectory(_worktrees.Main).LocalLinksInAsync(diff);
      var paths = links.Select(it => it.Link).Where(it => it.Text.Contains('/', StringComparison.Ordinal)); // The lines of the files have words that link too.
      paths.SelectMany(it => it.Resolve()).Select(it => it.FilePath).Must().SequenceEqual(
      [
         .. Enumerable.Repeat(FileAt(WithLettersOutsideAscii), 3), // It is new, so the diff has /dev/null in place of its path from before.
         .. Enumerable.Repeat(FileAt(WithSpaces), 4)
      ]);
   }

   string FileAt(string path) => Path.GetFullPath(path, _worktrees.Main);

   public ValueTask DisposeAsync()
   {
      _index.Dispose();
      _worktrees.Dispose();
      return ValueTask.CompletedTask;
   }
}
