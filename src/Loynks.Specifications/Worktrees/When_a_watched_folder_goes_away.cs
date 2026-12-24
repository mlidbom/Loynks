using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications.Worktrees;

public class When_a_watched_folder_goes_away
{
   [XF] public async Task its_links_disappear_and_return_with_the_folder()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.KeepOutEnclosingCheckoutAsync();
      await shop.CreateMainAsync();
      Directory.CreateDirectory(shop.Linked);
      await File.WriteAllTextAsync(Path.Combine(shop.Linked, "Refunds.cs"), "class Refund {}");
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(shop.Linked);
      var view = new OpenMessage(context, "Refund");
      (await view.LinksAsync()).Length.Must().Be(1);

      await view.RefreshAfter(() => Directory.Delete(shop.Linked, recursive: true), () => !context.Resolve("Refund").Any());
      index.ForDirectory(shop.Main).Resolve("Order.Save").Count.Must().Be(1);

      await view.RefreshAfter(() =>
      {
         Directory.CreateDirectory(shop.Linked);
         File.WriteAllText(Path.Combine(shop.Linked, "Refunds.cs"), "class Refund {}");
      }, () => context.Resolve("Refund").Any());
      index.GetDiagnostics().Must().BeEmpty();
   }
}
