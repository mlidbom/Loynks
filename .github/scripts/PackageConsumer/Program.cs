using Loynks;

var folder = Path.GetFullPath(args[0]);
var linked = Path.GetFullPath(args[1]);

#if WITH_LIBGIT2SHARP
// The host shares Loynks's LibGit2Sharp, whose settings apply to the whole process. It has both a custom
// extension and an explicit exclusion. Reading and rewriting just the visible extensions silently re-enables
// the excluded one.
LibGit2Sharp.GlobalSettings.SetExtensions("hostextension", "!noop");
var extensions = LibGit2Sharp.GlobalSettings.GetExtensions().ToArray();
if (!extensions.Contains("hostextension") || extensions.Contains("noop"))
   throw new InvalidOperationException("The host's custom extension settings were not established.");
var validatesOwners = LibGit2Sharp.GlobalSettings.GetOwnerValidation();
if (!validatesOwners) throw new InvalidOperationException("Git's check of a repository's owner must be on by default.");
#endif

using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(folder), new(linked)]));
await index.CatchUpAsync();
await VerifyCheckout(folder);
await VerifyCheckout(linked);
if (index.ForDirectory(folder).Resolve("LinkedOnly").Count != 0 ||
    index.ForDirectory(linked).Resolve("LinkedOnly").Single().FilePath != Path.Combine(linked, "LinkedOnly.cs"))
   throw new InvalidOperationException("The untracked class must be local to the linked worktree.");

#if WITH_LIBGIT2SHARP
if (!extensions.SequenceEqual(LibGit2Sharp.GlobalSettings.GetExtensions()))
   throw new InvalidOperationException("Loynks changed the host's Git extension settings.");
if (LibGit2Sharp.GlobalSettings.GetOwnerValidation() != validatesOwners)
   throw new InvalidOperationException("Loynks changed whether Git checks a repository's owner.");
Console.WriteLine("Verified the host's LibGit2Sharp settings.");
#endif

using (var supplied = new InMemorySourceIndex())
{
   var view = supplied.ForDirectory(folder);
   if (view.Resolve(Path.Combine(folder, "Purchases.cs")).Count != 0)
      throw new InvalidOperationException("The empty test double saw a real file.");
   supplied.AddMethod("Shop.Order.Save", Path.Combine(folder, "Fixture.cs"), line: 42);
   supplied.AddMethod("Shop.Order.Save", Path.Combine(folder, "..", "Other", "Orders.cs"), line: 12);
   var saved = (await view.FindLinksAsync("Order.Save")).Single();
   if (saved.ResolveAll().Single(it => !it.IsLocal).Destinations.Single().Position?.Line != 12)
      throw new InvalidOperationException("Lost the other folder's position.");
   var click = saved.LocalLinks.Single().Link;
   if (click.Resolve().Single().Position?.Line != 42) throw new InvalidOperationException("Lost the supplied position.");
}

async Task VerifyCheckout(string root)
{
   var context = index.ForDirectory(root);
   // Exercise the actual subscription calls across the package boundary, including the Compze return type.
   context.Changed += OnChange;
   context.Changed -= OnChange;

   var reference = (await context.FindLinksAsync("See Order.Save.")).Single();
   var target = reference.ResolveAll().Single(it => it.IsLocal).Destinations.Single();
   if (target.Kind is not LinkKind.Symbol.Member.Method ||
       target.FilePath != Path.Combine(root, "Purchases.cs") ||
       target.Declaration != "Shop.Purchasing.Order.Save()")
      throw new InvalidOperationException($"Unexpected destination for {reference.Text}: {target}");

   var hit = (await context.SearchFilesAsync("purch", 10)).Hits.Single();
   if (hit.Reference != "Purchases.cs" || hit.Places is not [{ IsLocal: true } local, { IsLocal: false }] || local.Root != root)
      throw new InvalidOperationException($"The file in both worktrees must be one hit with the local place first: {hit}");

   if (context.Resolve("Ignored.cs").Count != 0 || context.Resolve("Ignored").Count != 0)
      throw new InvalidOperationException("The consumer found a Git-ignored file or declaration.");

   Console.WriteLine($"Verified {reference.Text} in {target.FilePath} and the checkout's ignore rules.");
}

static void OnChange() => Console.WriteLine("Links changed.");
