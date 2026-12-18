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

   static Destination Save(string file, int line) =>
      new(new LinkKind.Symbol.Member.Method(), file, new FilePosition(line, 16), Method + "()");
}
