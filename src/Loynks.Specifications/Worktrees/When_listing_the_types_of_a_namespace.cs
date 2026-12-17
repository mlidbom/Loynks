using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public class When_listing_the_types_of_a_namespace(ShopWorktrees shop)
{
   readonly ShopWorktrees _shop = shop;
   ILinkContext Context => _shop.In(_shop.Linked);

   [XF] public void its_own_types_come_first_including_nested_types_then_those_under_it() =>
      Context.TypesInNamespace("Pricing").Select(it => it.Declaration).Must().SequenceEqual(
      [
         "Shop.Pricing.IPriceList", "Shop.Pricing.Price", "Shop.Pricing.Price.Currency",
         "Shop.Pricing.ProductCode", "Shop.Pricing.Quantity", "Shop.Pricing.Quote",
         "Shop.Pricing.QuoteFor", "Shop.Pricing.Unavailable",
         "Shop.Pricing.Campaigns.Offer", "Shop.Pricing.Campaigns.Offer", "Shop.Pricing.Campaigns.Offer"
      ]);

   [XF] public void each_conditional_declaration_opens_at_its_own_identifier() =>
      Context.TypesInNamespace("Pricing.Campaigns").Must().ContainExactlyInAnyOrder(Context.Resolve("Campaigns.Offer"));

   [XF] public void the_namespace_declarations_remain_available() =>
      Context.Resolve("Shop.Pricing").Where(it => it.Kind is LinkKind.Namespace).Count().Must().Be(2);

   [XF] public void a_type_is_not_a_namespace() => Context.TypesInNamespace("Price").Must().BeEmpty();

   [XF] public void namespace_case_matters() => Context.TypesInNamespace("pricing").Must().BeEmpty();

   [XF] public void a_nested_checkout_contributes_its_types_only_in_the_correct_worktree()
   {
      _shop.In(_shop.Main).TypesInNamespace("Shop.Sales").Must().BeEmpty();
      Context.TypesInNamespace("Shop.Sales").Single(it => it.Declaration == "Shop.Sales.Order.Line")
         .FilePath.Must().Be(Path.Combine(_shop.Nested, "Orders.cs"));
   }

   [XF] public async Task it_reflects_edits_and_distinguishes_similar_namespaces_in_one_file()
   {
      using var worktrees = new TemporaryShopWorktrees();
      await worktrees.CreateAsync();
      using var index = await SourceIndex.WatchAsync(worktrees.Config);
      var context = index.ForDirectory(worktrees.Main);
      var file = Path.Combine(worktrees.Main, "Extras.cs");
      await File.WriteAllTextAsync(file, """
         namespace First.Area { class One {} }
         namespace First.Areas { class Other {} }
         namespace Second.Area { class Two {} }
         namespace Second.Area.Detail { class Three {} }
         """);
      await index.CatchUpAsync();
      context.TypesInNamespace("Area").Select(it => it.Declaration).Must().SequenceEqual(
         ["First.Area.One", "Second.Area.Two", "Second.Area.Detail.Three"]);
      await File.WriteAllTextAsync(file, "namespace First.Area; class Changed {}");
      await index.CatchUpAsync();
      context.TypesInNamespace("Area").Single().Declaration.Must().Be("First.Area.Changed");
   }
}
