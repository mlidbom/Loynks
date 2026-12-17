using Loynks;

// Run outside the solution. A real Git checkout exercises LibGit2Sharp's native runtime as well.
var folder = Path.GetFullPath(args.Single());
using (var supplied = new InMemorySourceIndex())
{
   var view = supplied.ForDirectory(folder);
   if (view.Resolve(Path.Combine(folder, "Purchases.cs")).Count != 0)
      throw new InvalidOperationException("The empty test double saw a real file.");
   supplied.AddMethod("Shop.Order.Save", Path.Combine(folder, "Fixture.cs"), line: 42);
   var click = (await view.FindLinksAsync("Order.Save")).Single().Link;
   if (click.Resolve().Single().Position?.Line != 42) throw new InvalidOperationException("Lost the supplied position.");
}

using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new WatchFolderConfig(folder)]));
await index.CatchUpAsync();
var context = index.ForDirectory(folder);
// Exercise the actual subscription calls across the package boundary, including the Compze return type.
context.Changed += OnChange;
context.Changed -= OnChange;

var link = (await context.FindLinksAsync("See Order.Save.")).Single().Link;
var target = link.Resolve().Single();
if (target.Kind is not LinkKind.Symbol.Member.Method ||
    target.FilePath != Path.Combine(folder, "Purchases.cs") ||
    target.Declaration != "Shop.Purchasing.Order.Save()")
   throw new InvalidOperationException($"Unexpected destination for {link.Text}: {target}");

if (context.Resolve("Ignored.cs").Count != 0 || context.Resolve("Ignored").Count != 0)
   throw new InvalidOperationException("The consumer found a Git-ignored file or declaration.");

Console.WriteLine($"Verified {link.Text} in {target.FilePath} and the checkout's ignore rules.");

static void OnChange() => Console.WriteLine("Links changed.");
