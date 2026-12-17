using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Follow an unstaged class and a Markdown file through changes to their paths in the linked Shop.</summary>
public sealed class ChangingShopFiles : IAsyncLifetime
{
   const string Message = "Refunds.cs Returns.cs Refund";
   const string Notes = "Refunds.md Private.md";

   string _folder = null!;
   internal string Refunds => Path.Combine(_folder, "Refunds.cs");
   internal string Returns => Path.Combine(_folder, "Returns.cs");
   internal string Recased => Path.Combine(_folder, "returns.CS");
   internal string Markdown => Path.Combine(_folder, "Refunds.md");

   internal string[] Initially { get; private set; } = null!;
   internal View AfterCreation { get; private set; } = null!;
   internal View AfterRename { get; private set; } = null!;
   internal View AfterChangingCase { get; private set; } = null!;
   internal View AfterDeletion { get; private set; } = null!;
   internal IReadOnlyList<Destination> OldFileAfterRename { get; private set; } = null!;
   internal Destination NewMarkdown { get; private set; } = null!;
   internal string[] MovedToIgnoredPath { get; private set; } = null!;
   internal List<string> LinksInMain { get; } = [];

   internal sealed record View(string[] Links, IReadOnlyList<Destination> File, IReadOnlyList<Destination> Class);

   public async ValueTask InitializeAsync()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      _folder = Path.Combine(worktrees.Linked, "Shop.Purchasing");
      await File.WriteAllTextAsync(Path.Combine(_folder, ".gitignore"), "Private.md\n");

      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();
      var main = new OpenMessage(index.ForDirectory(worktrees.Main), $"{Message} {Notes}");
      var linked = index.ForDirectory(worktrees.Linked);
      await FollowClassFile(linked, main);
      await FollowMarkdownFile(linked, main);
   }

   async Task FollowClassFile(ILinkContext linked, OpenMessage main)
   {
      var message = new OpenMessage(linked, Message);
      Initially = TextOf(await message.LinksAsync());

      var created = await message.RefreshAfter(
         () => File.WriteAllText(Refunds, "namespace Shop.Purchasing;\npublic class Refund {}\n"),
         () => linked.Resolve("Refund").Any());
      var originalFile = created.Single(it => it.Text == "Refunds.cs");
      var originalClass = created.Single(it => it.Text == "Refund");
      AfterCreation = Capture(created, originalFile);
      LinksInMain.AddRange(TextOf(await main.LinksAsync()));

      var renamed = await message.RefreshAfter(() => File.Move(Refunds, Returns),
         () => linked.Resolve("Returns.cs").Any() && !linked.Resolve("Refunds.cs").Any());
      var renamedFile = renamed.Single(it => it.Text == "Returns.cs");
      AfterRename = Capture(renamed, renamedFile);
      OldFileAfterRename = originalFile.Resolve();
      LinksInMain.AddRange(TextOf(await main.LinksAsync()));

      var recased = await message.RefreshAfter(() => File.Move(Returns, Recased),
         () => linked.Resolve("Returns.cs").Any(it => it.FilePath == Recased));
      AfterChangingCase = Capture(recased, renamedFile);

      var deleted = await message.RefreshAfter(() => File.Delete(Recased),
         () => !linked.Resolve("Returns.cs").Any(it => it.FilePath == Recased));
      AfterDeletion = Capture(deleted, renamedFile);

      View Capture(ILink[] visible, ILink savedFile) => new(TextOf(visible), savedFile.Resolve(), originalClass.Resolve());
   }

   async Task FollowMarkdownFile(ILinkContext linked, OpenMessage main)
   {
      var notes = new OpenMessage(linked, Notes);
      var added = await notes.RefreshAfter(() => File.WriteAllText(Markdown, "# Refunds"), () => linked.Resolve("Refunds.md").Any());
      NewMarkdown = added.Single().Resolve().Single();
      LinksInMain.AddRange(TextOf(await main.LinksAsync()));
      var moved = await notes.RefreshAfter(() => File.Move(Markdown, Path.Combine(_folder, "Private.md")),
         () => !linked.Resolve("Refunds.md").Any());
      MovedToIgnoredPath = TextOf(moved);
   }

   static string[] TextOf(ILink[] links) => links.Select(it => it.Text).ToArray();

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
