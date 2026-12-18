using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

[Collection<ShopsInGit>]
public abstract class When_one_index_covers_two_shop_worktrees(ShopWorktrees shop, string directory) : IAsyncLifetime
{
   const string PurchasingSave = "Shop.Purchasing.Order.Save";
   const string Message = $"{PurchasingSave} Purchases.cs Orders.cs Shop.Sales.Order When.cs When Receipt.cs Receipt";

   readonly ILinkContext _context = shop.In(directory);
   IReadOnlyList<LinkSpan> _links = null!;

   public async ValueTask InitializeAsync() => _links = await _context.LocalLinksInAsync(Message);
   public ValueTask DisposeAsync() => ValueTask.CompletedTask;

   ILink LinkFor(string text) => _links.Single(it => it.Link.Text == text).Link;
   Destination OnlyDestinationOf(string text) => LinkFor(text).Resolve().Single();

   public class from_the_main_worktree(ShopWorktrees shop)
      : When_one_index_covers_two_shop_worktrees(shop, shop.Main)
   {
      readonly string _purchases = Path.Combine(shop.Main, "Shop.Purchasing", "Purchases.cs");

      [XF] public void only_the_main_file_is_offered() =>
         OnlyDestinationOf("Purchases.cs").FilePath.Must().Be(_purchases);

      [XF] public void save_is_on_its_committed_line_in_the_main_worktree() =>
         OnlyDestinationOf(PurchasingSave).Must().Be(new Destination(new LinkKind.Symbol.Member.Method(),
            _purchases, new FilePosition(7, 16), PurchasingSave + "()"));

      [XF] public void the_ignored_folder_without_a_repository_contributes_no_links() =>
         _links.Select(it => it.Link.Text).Must().SequenceEqual([PurchasingSave, "Purchases.cs", "Shop", "Order"]);

      [XF] public void the_outer_namespace_in_the_fallback_has_no_sales_destinations() =>
         LinkFor("Shop").Resolve().Select(it => Path.GetDirectoryName(it.FilePath)).Distinct().Single()
            .Must().Be(Path.GetDirectoryName(_purchases));

      [XF] public void the_unmatched_sales_reference_falls_back_to_the_local_purchasing_class() =>
         OnlyDestinationOf("Order").FilePath.Must().Be(_purchases);
   }

   public class from_purchasing_in_the_linked_worktree(ShopWorktrees shop)
      : When_one_index_covers_two_shop_worktrees(shop, Path.Combine(shop.Linked, "Shop.Purchasing"))
   {
      readonly string _purchases = Path.Combine(shop.Linked, "Shop.Purchasing", "Purchases.cs");
      readonly string _sales = shop.Nested;

      [XF] public void only_the_linked_file_is_offered() =>
         OnlyDestinationOf("Purchases.cs").FilePath.Must().Be(_purchases);

      [XF] public void save_is_on_its_unstaged_line_in_the_linked_worktree() =>
         OnlyDestinationOf(PurchasingSave).Must().Be(new Destination(new LinkKind.Symbol.Member.Method(),
            _purchases, new FilePosition(47, 16), PurchasingSave + "()"));

      [XF] public void the_nested_repository_contributes_its_tracked_file_despite_both_ignore_rules() =>
         OnlyDestinationOf("Orders.cs").FilePath.Must().Be(Path.Combine(_sales, "Orders.cs"));

      [XF] public void the_class_in_the_tracked_file_links() =>
         OnlyDestinationOf("Shop.Sales.Order").FilePath.Must().Be(Path.Combine(_sales, "Orders.cs"));

      [XF] public void the_new_file_links_before_git_add() =>
         OnlyDestinationOf("When.cs").FilePath.Must().Be(Path.Combine(_sales, "When.cs"));

      [XF] public void the_new_class_links_before_git_add() =>
         OnlyDestinationOf("When").Declaration.Must().Be("Shop.Sales.When");

      [XF] public void the_ignored_untracked_file_does_not_link() => _context.Resolve("Receipt.cs").Must().BeEmpty();
      [XF] public void its_class_does_not_link_either() => _context.Resolve("Receipt").Must().BeEmpty();
   }

   public class from_inside_the_nested_repository(ShopWorktrees shop)
      : When_one_index_covers_two_shop_worktrees(shop, shop.Nested)
   {
      readonly string _sales = shop.Nested;

      [XF] public void only_the_nested_files_and_symbols_link() =>
         _links.Select(it => it.Link.Text).Must().SequenceEqual(["Shop", "Order.Save", "Orders.cs", "Shop.Sales.Order", "When.cs", "When"]);

      [XF] public void the_outer_namespace_in_the_fallback_has_no_purchasing_destinations() =>
         LinkFor("Shop").Resolve().Select(it => Path.GetDirectoryName(it.FilePath)).Distinct().Single().Must().Be(_sales);

      [XF] public void the_parent_file_is_out_of_scope() => _context.Resolve("Purchases.cs").Must().BeEmpty();
      [XF] public void the_parent_property_is_out_of_scope() => _context.Resolve("IsSaved").Must().BeEmpty();
      [XF] public void the_parent_method_is_out_of_scope() => _context.Resolve(PurchasingSave).Must().BeEmpty();
      [XF] public async Task the_parent_cannot_contribute_a_second_order() =>
         (await _context.LocalLinksInAsync("Order")).Single().Link.Resolve().Single().Declaration.Must().Be("Shop.Sales.Order");

      [XF] public void the_fallback_for_save_offers_only_the_two_sales_overloads() =>
         LinkFor("Order.Save").Resolve().Select(it => it.Declaration).Must().ContainExactlyInAnyOrder(
            ["Shop.Sales.Order.Save()", "Shop.Sales.Order.Save(string reason)"]);
   }
}
