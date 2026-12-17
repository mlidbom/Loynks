using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Move a populated directory into the linked worktree without writing any of its files there.</summary>
public sealed class MovingShopFolder : IAsyncLifetime
{
   const string OldPath = "Drafts/Details/Manifests.cs";
   const string NewPath = "Released/Details/Manifests.cs";
   const string Message = $"Manifests.cs Manifest Packing.md {OldPath} {NewPath} DispatchNote";

   internal string ReleasedFile { get; private set; } = null!;
   internal string[] OnArrival { get; private set; } = null!;
   internal string[] AfterRename { get; private set; } = null!;
   internal IReadOnlyList<Destination> OldPathAfterRename { get; private set; } = null!;
   internal Destination FileAfterRename { get; private set; } = null!;
   internal Destination ClassAfterRename { get; private set; } = null!;
   internal Destination LaterDeclaration { get; private set; } = null!;
   internal string[] AfterDeletion { get; private set; } = null!;
   internal IReadOnlyList<Destination> SavedDestinationsAfterDeletion { get; private set; } = null!;
   internal List<string> LinksInMain { get; } = [];

   public async ValueTask InitializeAsync()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      var drafts = Path.Combine(worktrees.Linked, "Drafts");
      var released = Path.Combine(worktrees.Linked, "Released");
      ReleasedFile = Path.Combine(released, "Details", "Manifests.cs");
      var details = Directory.CreateDirectory(Path.Combine(worktrees.OutsideBoth, "Details"));
      await File.WriteAllTextAsync(Path.Combine(details.FullName, "Manifests.cs"), "public class Manifest {}");
      await File.WriteAllTextAsync(Path.Combine(worktrees.OutsideBoth, "Packing.md"), "# Packing");

      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      await index.CatchUpAsync();
      var linked = index.ForDirectory(worktrees.Linked);
      var view = new OpenMessage(linked, Message);
      var main = new OpenMessage(index.ForDirectory(worktrees.Main), Message);

      var arrived = await view.RefreshAfter(() => Directory.Move(worktrees.OutsideBoth, drafts),
         () => linked.Resolve(OldPath).Any());
      OnArrival = TextOf(arrived);
      var file = arrived.Single(it => it.Text == "Manifests.cs");
      var symbol = arrived.Single(it => it.Text == "Manifest");
      var relative = arrived.Single(it => it.Text == OldPath);
      LinksInMain.AddRange(TextOf(await main.LinksAsync()));

      var renamed = await view.RefreshAfter(() => Directory.Move(drafts, released),
         () => linked.Resolve(NewPath).Any() && !linked.Resolve(OldPath).Any());
      AfterRename = TextOf(renamed);
      OldPathAfterRename = relative.Resolve();
      FileAfterRename = file.Resolve().Single();
      ClassAfterRename = symbol.Resolve().Single();

      var later = await view.RefreshAfter(() =>
      {
         var notes = Directory.CreateDirectory(Path.Combine(released, "Notes"));
         File.WriteAllText(Path.Combine(notes.FullName, "Notes.cs"), "class DispatchNote {}");
      }, () => linked.Resolve("DispatchNote").Any());
      LaterDeclaration = later.Single(it => it.Text == "DispatchNote").Resolve().Single();
      LinksInMain.AddRange(TextOf(await main.LinksAsync()));

      // The OS can report deletion of the two subfolders before the file in their parent.
      var deleted = await view.RefreshAfter(() => Directory.Delete(released, recursive: true),
         () => !linked.Resolve(NewPath).Any() && !linked.Resolve("DispatchNote").Any() && !linked.Resolve("Packing.md").Any());
      AfterDeletion = TextOf(deleted);
      SavedDestinationsAfterDeletion = [.. file.Resolve(), .. symbol.Resolve()];
   }

   static string[] TextOf(ILink[] links) => links.Select(it => it.Text).ToArray();

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
