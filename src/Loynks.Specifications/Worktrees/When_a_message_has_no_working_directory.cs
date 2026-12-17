using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_a_message_has_no_working_directory
{
   [XF] public async Task an_index_without_roots_can_refresh_a_message_after_an_absolute_path_is_confirmed()
   {
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([]));
      var context = index.ForAbsolutePaths(new Dictionary<string, string> { ["TEMP"] = IndexedShop.Folder });
      const string text = @"%TEMP%\Shop.Purchasing\Purchases.cs:7";
      var message = new OpenMessage(context, $"See {text} or Order.Save in Purchases.cs.");
      var links = await message.RefreshAfter(() => context.Resolve(text), () => context.Resolve(text).Any());
      var link = links.Single();
      link.Text.Must().Be(text);
      link.Resolve().Single().Must().Be(new Destination(new LinkKind.File(), IndexedShop.File("Shop.Purchasing/Purchases.cs"),
                                                      new FilePosition(7), null));
      context.Resolve(link.Text).Single().Must().Be(link.Resolve().Single());
   }

   [XF] public async Task a_watched_checkout_contributes_no_relative_paths_symbols_or_namespace_types()
   {
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(IndexedShop.Folder)]));
      await index.CatchUpAsync();
      var context = index.ForAbsolutePaths();
      var path = IndexedShop.File("Shop.Purchasing/Purchases.cs");
      var links = await context.FindLinksAsync($"Shop.Purchasing/Purchases.cs Order.Save Purchases.cs {path}");
      links.Single().Link.Resolve().Single().FilePath.Must().Be(path);
      context.Resolve("Order").Must().BeEmpty();
      context.TypesInNamespace("Pricing").Must().BeEmpty();
   }

   [XF] public async Task catching_up_covers_full_paths_with_no_watched_folders()
   {
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([]));
      var context = index.ForAbsolutePaths();
      var path = IndexedShop.File("Shop Docs/Return Policy.md");
      await context.FindLinksAsync(path);
      await index.CatchUpAsync();
      context.Resolve(path).Single().FilePath.Must().Be(path);
   }
}
