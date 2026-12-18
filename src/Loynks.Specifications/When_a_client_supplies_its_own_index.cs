using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public class When_a_client_supplies_its_own_index : IDisposable
{
   const string Root = @"C:\Shop";
   const string Orders = @"C:\Shop\Sales\Orders.cs";
   readonly InMemorySourceIndex _index = new();
   ILinkContext Context => _index.ForDirectory(Root);

   [XF] public async Task an_empty_double_cannot_find_even_an_existing_file_on_disk()
   {
      SourceIndex client = _index;
      var real = IndexedShop.File("Shop.Purchasing/Purchases.cs");
      var context = client.ForAbsolutePaths();
      (await context.LocalLinksInAsync(real)).Must().BeEmpty();
      await client.CatchUpAsync();
      context.Resolve(real).Must().BeEmpty();
      client.GetDiagnostics().Must().BeEmpty();
   }

   [XF] public async Task the_supplied_file_is_the_only_one_available_for_absolute_paths_and_variables()
   {
      var context = _index.ForAbsolutePaths(new Dictionary<string, string> { ["TEMP"] = Root });
      _index.AddFile(@"C:\Shop\Terms.md");
      var span = (await context.LocalLinksInAsync(@"Read %TEMP%\Terms.md:7 or Terms.md.")).Single();
      span.Link.Resolve().Single().Must().Be(new Destination(new LinkKind.File(), @"C:\Shop\Terms.md", new FilePosition(7), null));
   }

   [XF] public async Task a_view_can_draw_and_click_a_method_without_a_source_file()
   {
      _index.AddMethod("Shop.Order.Save", Orders, line: 7);
      var context = Context;
      var span = (await context.LocalLinksInAsync("See Order.Save.")).Single();
      span.Range.Must().Be(4..14);
      span.Link.Kinds.Single().Must().BeExactType<LinkKind.Symbol.Member.Method>();
      span.Link.Resolve().Single().Must().Be(new Destination(new LinkKind.Symbol.Member.Method(), Orders,
                                                           new FilePosition(7, 1), "Shop.Order.Save()"));
      context.Resolve("Orders.cs").Single().FilePath.Must().Be(Orders);
   }

   [XF] public async Task an_ambiguous_click_offers_only_the_supplied_overloads_in_scope()
   {
      _index.AddMethod("Shop.Order.Save", Orders, line: 7);
      _index.AddMethod("Shop.Order.Save", Orders, line: 10, signature: "Shop.Order.Save(string reason)");
      _index.AddMethod("Shop.Order.Save", @"D:\Elsewhere\Orders.cs", line: 42);
      var span = (await Context.LocalLinksInAsync("Save")).Single();
      span.Link.Resolve().Select(it => it.Declaration).Must().ContainExactlyInAnyOrder(
         ["Shop.Order.Save()", "Shop.Order.Save(string reason)"]);
   }

   [XF] public void clients_can_supply_namespaces_types_and_members()
   {
      _index.AddType("Shop.Sales.Order", Orders, line: 3);
      _index.AddSymbol("Shop.Sales.Order.Id", Orders, new LinkKind.Symbol.Member.Property(), new FilePosition(6, 14));
      Context.Resolve("Sales").Single().Must().Be(new Destination(new LinkKind.Namespace(), Orders, new FilePosition(3, 1), "Shop.Sales"));
      Context.Resolve("Order.Id").Single().Kind.Must().BeExactType<LinkKind.Symbol.Member.Property>();
   }

   [XF] public async Task a_changed_scenario_refreshes_a_view_and_its_original_link()
   {
      var context = Context;
      var refreshes = 0;
      context.Changed += Refresh;
      _index.AddMethod("Order.Save", Orders, line: 7);
      var link = (await context.LocalLinksInAsync("Order.Save")).Single().Link;
      _index.RemoveFile(Orders);
      link.Resolve().Must().BeEmpty();
      _index.AddMethod("Order.Save", Orders, line: 47, column: 16);
      link.Resolve().Single().Position.Must().Be(new FilePosition(47, 16));
      context.Changed -= Refresh;
      _index.RemoveFile(Orders);
      refreshes.Must().Be(3);

      void Refresh() => refreshes++;
   }

   [XF] public void catch_up_has_no_work_to_wait_for() => _index.CatchUpAsync().IsCompletedSuccessfully.Must().BeTrue();

   [XF] public void a_cancelled_wait_is_still_cancelled() =>
      _index.CatchUpAsync(new CancellationToken(canceled: true)).IsCanceled.Must().BeTrue();

   public void Dispose()
   {
      _index.Dispose();
      GC.SuppressFinalize(this);
   }
}
