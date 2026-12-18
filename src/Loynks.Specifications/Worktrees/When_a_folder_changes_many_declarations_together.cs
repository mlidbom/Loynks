using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_a_folder_changes_many_declarations_together
{
   [XF] public async Task every_overload_moves_and_disappears_without_displacing_the_unchanged_files()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      var incoming = Directory.CreateDirectory(shop.OutsideBoth).FullName;
      var added = Path.Combine(shop.Linked, "Incoming");
      var moved = Path.Combine(shop.Linked, "Moved");
      const int count = 300;
      for (var i = 0; i < count; i++)
         await File.WriteAllTextAsync(Path.Combine(incoming, $"Line{i}.cs"),
            $"namespace Shop.Purchasing; class Line{i} {{ public void Save() {{}} public void Save(int n) {{}} }}");

      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(shop.Linked);
      var message = new OpenMessage(context, "Save");
      var link = (await context.FindLinksAsync("Save")).Single();
      var original = link.ResolveAll();
      var local = original.Single(it => it.IsLocal).Destinations;
      var other = original.Single(it => !it.IsLocal).Destinations;
      var total = local.Count + 2 * count;

      await message.RefreshAfter(() => Directory.Move(incoming, added), () => context.Resolve("Save").Count == total);
      var beforeMove = link.ResolveAll().Single(it => it.IsLocal).Destinations;
      beforeMove.Count.Must().Be(total);

      await message.RefreshAfter(() => Directory.Move(added, moved), () => context.Resolve("Moved/Line0.cs").Any());
      var afterMove = link.ResolveAll();
      var updated = afterMove.Single(it => it.IsLocal).Destinations;
      updated.Count.Must().Be(total);
      updated.Except(local).Select(it => it.FilePath).Must().ContainExactlyInAnyOrder(
         Enumerable.Range(0, count).SelectMany(i => Enumerable.Repeat(Path.Combine(moved, $"Line{i}.cs"), 2)));
      afterMove.Single(it => !it.IsLocal).Destinations.Must().ContainExactlyInAnyOrder(other);
      beforeMove.Except(local).All(it => Path.GetDirectoryName(it.FilePath) == added).Must().BeTrue();

      await message.RefreshAfter(() => Directory.Move(moved, incoming), () => context.Resolve("Save").Count == local.Count);
      link.ResolveAll().Single(it => it.IsLocal).Destinations.Must().ContainExactlyInAnyOrder(local);
      context.Resolve("Line0").Must().BeEmpty();
      index.GetDiagnostics().Must().BeEmpty();
   }

   [XF] public async Task an_ignore_change_can_reselect_a_namespace_without_affecting_sibling_worktrees()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      var first = Path.Combine(shop.Linked, "A.cs");
      await File.WriteAllTextAsync(first, "namespace Shop.Purchasing; class Extra { void Save() {} }");
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(shop.Linked);
      var message = new OpenMessage(context, "Shop.Purchasing");
      var link = (await context.FindLinksAsync("Shop.Purchasing")).Single();
      var original = link.ResolveAll();
      original.Single(it => it.IsLocal).Destinations.Single().FilePath.Must().Be(first);
      var other = original.Single(it => !it.IsLocal).Destinations.Single();

      var ignore = Path.Combine(shop.Linked, ".gitignore");
      var rules = await File.ReadAllTextAsync(ignore);
      await message.RefreshAfterAsync(() => File.AppendAllTextAsync(ignore, "A.cs\n"),
                                      () => !context.Resolve("Extra.Save").Any());
      var after = link.ResolveAll();
      after.Single(it => !it.IsLocal).Destinations.Single().Must().Be(other);
      after.Single(it => it.IsLocal).Destinations.Single().FilePath.Must().Be(
         Path.Combine(shop.Linked, "Shop.Purchasing", "Basket.cs"));

      await message.RefreshAfterAsync(() => File.WriteAllTextAsync(ignore, rules),
                                      () => context.Resolve("Extra.Save").Any());
      link.ResolveAll().Single(it => it.IsLocal).Destinations.Single().FilePath.Must().Be(first);
   }
}
