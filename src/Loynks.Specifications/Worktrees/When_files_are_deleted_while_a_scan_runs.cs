using System.Runtime.Versioning;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>The scan has listed the folder, in alphabetical order, and is about to read Basket.cs when the others are deleted.</summary>
[SupportedOSPlatform("windows")]
public class When_files_are_deleted_while_a_scan_runs : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _shop = new();
   SourceIndex _index = null!;
   ILinkContext _context = null!;
   Exception? _failure;

   string PathOf(string file) => Path.Combine(_shop.Main, file);

   public async ValueTask InitializeAsync()
   {
      Directory.CreateDirectory(PathOf("Invoices"));
      await _shop.KeepOutEnclosingCheckoutAsync();
      await File.WriteAllTextAsync(PathOf("Basket.cs"), "class Basket {}");
      await File.WriteAllTextAsync(PathOf("Invoices/Invoice.cs"), "class Invoice {}");
      await File.WriteAllTextAsync(PathOf("Refund.cs"), "class Refund {}");
      await File.WriteAllTextAsync(PathOf("Sale.cs"), "class Sale {}");

      _index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(_shop.Main)]) { UpdateInterval = TimeSpan.FromHours(1) });
      await _index.CatchUpAsync();
      _context = _index.ForDirectory(_shop.Main);
      _context.Resolve("Invoice").Count.Must().Be(1);
      _context.Resolve("Refund").Count.Must().Be(1);

      Task catchUp;
      using (var barrier = new FileOpenBarrier(PathOf("Basket.cs")))
      {
         catchUp = _index.CatchUpAsync();
         await barrier.ReachedAsync();
         Directory.Delete(PathOf("Invoices"), recursive: true);
         File.Delete(PathOf("Refund.cs"));
      }
      _failure = await Record.ExceptionAsync(() => catchUp);
   }

   [XF] public void a_catch_up_succeeds() => _failure.Must().BeNull();
   [XF] public void no_issue_is_reported() => _index.GetDiagnostics().Must().BeEmpty();
   [XF] public void the_deleted_file_no_longer_links() => _context.Resolve("Refund.cs").Must().BeEmpty();
   [XF] public void a_class_in_the_deleted_file_no_longer_links() => _context.Resolve("Refund").Must().BeEmpty();
   [XF] public void a_file_in_the_deleted_folder_no_longer_links() => _context.Resolve("Invoice.cs").Must().BeEmpty();
   [XF] public void the_other_files_still_link() => new[] { "Basket", "Sale" }.SelectMany(_context.Resolve).Count().Must().Be(2);

   public ValueTask DisposeAsync()
   {
      _index.Dispose();
      _shop.Dispose();
      return ValueTask.CompletedTask;
   }
}
