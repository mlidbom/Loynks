using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_identical_sources_share_declarations
{
   const string Method = "Shop.Purchasing.Order.Save";
   const string Reference = "Order.Save";

   [XF] public async Task every_copy_has_its_own_destination_even_after_a_single_copy_changes()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      var original = Path.Combine(shop.Main, "Shop.Purchasing", "Purchases.cs");
      var copy = Path.Combine(shop.Main, "Copy.cs");
      File.Copy(original, copy);
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();

      var context = index.ForDirectory(shop.Main);
      var link = (await context.LocalLinksInAsync(Reference)).Single().Link;
      link.Kinds.Single().Must().BeExactType<LinkKind.Symbol.Member.Method>();
      var before = link.Resolve();
      before.Must().ContainExactlyInAnyOrder([Save(original, 7), Save(copy, 7)]);

      await File.WriteAllTextAsync(copy, "\n" + await File.ReadAllTextAsync(original));
      await index.CatchUpAsync();
      link.Resolve().Must().ContainExactlyInAnyOrder([Save(original, 7), Save(copy, 8)]);
      before.Must().ContainExactlyInAnyOrder([Save(original, 7), Save(copy, 7)]);

      File.Delete(copy);
      await index.CatchUpAsync();
      link.Resolve().Single().Must().Be(Save(original, 7));
      index.ForDirectory(shop.Linked).Resolve(Reference).Single().Must().Be(
         Save(Path.Combine(shop.Linked, "Shop.Purchasing", "Purchases.cs"), 7));
   }

   [XF] public async Task a_long_scan_and_a_later_click_preserve_every_overload_and_position()
   {
      using var index = new InMemorySourceIndex();
      const string file = @"C:\Shop\Commands.cs";
      var expected = Enumerable.Range(1, 251).Select(line => new Destination(new LinkKind.Symbol.Member.Method(),
         file, new FilePosition(line, 4), $"{Method}(Item{line} item)")).ToArray();
      foreach (var target in expected)
         index.AddMethod(Method, file, target.Position!.Value.Line, 4, target.Declaration);

      var context = index.ForDirectory(@"C:\Shop");
      var links = await context.LocalLinksInAsync(string.Join(' ', Enumerable.Repeat(Reference, 1000)));
      links.Count.Must().Be(1000);
      links.SelectMany(it => it.Link.Kinds).Distinct().Single().Must().BeExactType<LinkKind.Symbol.Member.Method>();
      links.Last().Link.Resolve().Must().ContainExactlyInAnyOrder(expected);
      context.Resolve(Reference).Must().ContainExactlyInAnyOrder(expected);
   }

   [XF] public async Task a_common_sname_keeps_every_overload_as_files_are_added_replaced_and_removed()
   {
      using var index = new InMemorySourceIndex();
      const string root = @"C:\Shop";
      var context = index.ForDirectory(root);
      const int count = 650;
      for (var i = 0; i < count; i++)
         index.AddMethod($"Shop.Order{i}.Save", FileAt(i), 7);

      var link = (await context.FindLinksAsync("Save")).Single();
      var original = link.ResolveAll().Single().Destinations;
      index.RemoveFile(FileAt(42));
      index.AddMethod("Shop.Order42.Save", FileAt(42), 8);
      index.AddMethod("Shop.Order42.Save", FileAt(42), 9, signature: "Shop.Order42.Save(int units)");
      var current = link.ResolveAll().Single().Destinations;
      current.Count.Must().Be(count + 1);
      current.Where(it => it.FilePath == FileAt(42)).Select(it => it.Position!.Value.Line)
         .Must().ContainExactlyInAnyOrder([8, 9]);
      original.Single(it => it.FilePath == FileAt(42)).Position!.Value.Line.Must().Be(7);

      for (var i = 1; i < count; i++) index.RemoveFile(FileAt(i));
      link.ResolveAll().Single().Destinations.Single().Declaration.Must().Be("Shop.Order0.Save()");
      index.RemoveFile(FileAt(0));
      link.ResolveAll().Must().BeEmpty();

      static string FileAt(int i) => Path.Combine(root, $"Order{i}.cs");
   }

   [XF] public async Task a_large_namespace_keeps_one_winner_per_checkout_when_the_shortest_file_changes()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      var folder = Directory.CreateDirectory(Path.Combine(shop.Main, "Copies"));
      for (var i = 0; i < 550; i++)
         await File.WriteAllTextAsync(Path.Combine(folder.FullName, $"Copy{i}.cs"), "namespace Shop.Purchasing;");
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var view = index.ForDirectory(shop.Main);
      var message = new OpenMessage(view, "Shop.Purchasing");
      var saved = (await view.FindLinksAsync("Shop.Purchasing")).Single();
      var previous = saved.ResolveAll();
      var winner = previous.Single(it => it.IsLocal).Destinations.Single().FilePath;
      winner.Must().Be(Path.Combine(folder.FullName, "Copy0.cs"));
      await message.RefreshAfter(() => File.Delete(winner), () => !view.Resolve("Copy0.cs").Any());
      var updated = saved.ResolveAll();
      updated.Single(it => it.IsLocal).Destinations.Single().FilePath.Must().Be(Path.Combine(folder.FullName, "Copy1.cs"));
      updated.Single(it => !it.IsLocal).Destinations.Single().Must().Be(previous.Single(it => !it.IsLocal).Destinations.Single());
   }

   static Destination Save(string file, int line) =>
      new(new LinkKind.Symbol.Member.Method(), file, new FilePosition(line, 16), Method + "()");
}
