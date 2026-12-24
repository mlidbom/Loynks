using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_changes_wait_for_the_next_update : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _shop = new();
   SourceIndex? _index;
   ILinkContext _context = null!;
   int _refreshes;

   public async ValueTask InitializeAsync()
   {
      await _shop.CreateAsync();
      await File.WriteAllTextAsync(PathOf("Sketch.cs"), "class Sketch {}");
   }

   async Task WatchAsync(TimeSpan interval)
   {
      _index = await SourceIndex.WatchAsync(_shop.Config with { UpdateInterval = interval });
      await _index.CatchUpAsync();
      _context = _index.ForDirectory(_shop.Linked);
      _context.Changed += () => Interlocked.Increment(ref _refreshes);
   }

   string PathOf(string file) => Path.Combine(_shop.Linked, file);

   [XF] public async Task one_update_and_one_notification_cover_every_kind_of_change()
   {
      await WatchAsync(TimeSpan.FromSeconds(2));
      var view = new OpenMessage(_context, "Refund Invoice Sketch Basket Order.Save");
      (await TextsIn(view)).Must().SequenceEqual(["Sketch", "Basket", "Order.Save"]);

      await view.RefreshAfter(() =>
      {
         File.WriteAllText(PathOf("Refunds.cs"), "class Refund {}");
         Directory.CreateDirectory(PathOf("Invoices"));
         File.WriteAllText(PathOf("Invoices/Invoices.cs"), "class Invoice {}");
         File.AppendAllText(PathOf(".gitignore"), "Sketch.cs\n");
         File.Delete(PathOf("Shop.Purchasing/Basket.cs"));
      }, ready: () => true);

      (await TextsIn(view)).Must().SequenceEqual(["Refund", "Invoice", "Order.Save"]);
      await _index!.CatchUpAsync();
      _refreshes.Must().Be(1);
   }

   [XF] public async Task continuous_saves_all_arrive_in_updates_at_least_an_interval_apart()
   {
      var interval = TimeSpan.FromMilliseconds(200);
      await WatchAsync(interval);
      var elapsed = Stopwatch.StartNew();
      const int count = 50;
      await new OpenMessage(_context, "Refund").RefreshAfterAsync(async () =>
      {
         for (var i = 0; i < count; i++)
         {
            await File.WriteAllTextAsync(PathOf($"Refund{i}.cs"), $"class Refund{i} {{}}");
            await Task.Delay(20);
         }
      }, ready: () => Enumerable.Range(0, count).All(i => _context.Resolve($"Refund{i}").Any()));

      // The system's clock ticks every 16 ms, so a timer can end that much early.
      ((double)_refreshes).Must().BeLessThanOrEqualTo(elapsed.Elapsed / (interval - TimeSpan.FromMilliseconds(16)));
   }

   [XF] public async Task updates_that_take_longer_than_the_interval_still_leave_it_between_them()
   {
      await WatchAsync(TimeSpan.FromMilliseconds(200));
      var updates = new ConcurrentQueue<long>();
      _context.Changed += () => updates.Enqueue(Stopwatch.GetTimestamp());
      await using var locked = LockSketch();
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
      for (var i = 0; updates.Count < 4; i++)
      {
         NotifyOfLocked(locked);
         await File.WriteAllTextAsync(PathOf($"Refund{i}.cs"), $"class Refund{i} {{}}");
         await Task.Delay(20, timeout.Token);
      }

      // Each update tries the locked file for 310 ms. Without the interval between them they would be about that far apart.
      var times = updates.Take(4).ToArray();
      (Stopwatch.GetElapsedTime(times[0], times[^1]) / (times.Length - 1)).Must().BeGreaterThan(TimeSpan.FromMilliseconds(410));
   }

   [XF] public async Task a_file_saved_while_an_update_runs_is_in_the_next_one()
   {
      await WatchAsync(TimeSpan.FromMilliseconds(50));
      await new OpenMessage(_context, "Refund").RefreshAfterAsync(async () =>
      {
         await using var locked = LockSketch();
         NotifyOfLocked(locked);
         await Task.Delay(150);
         await File.WriteAllTextAsync(PathOf("Refunds.cs"), "class Refund {}");
      }, ready: () => _context.Resolve("Refund").Any());
   }

   /// <summary>An update keeps trying to read a locked file for 310 ms.</summary>
   FileStream LockSketch() => new(PathOf("Sketch.cs"), FileMode.Open, FileAccess.Write, FileShare.None);

   static void NotifyOfLocked(FileStream file) => File.SetLastWriteTimeUtc(file.SafeFileHandle, DateTime.UtcNow);

   [XF] public async Task a_change_after_a_catch_up_in_the_same_interval_still_arrives()
   {
      await WatchAsync(TimeSpan.FromMilliseconds(500));
      await File.WriteAllTextAsync(PathOf("Refunds.cs"), "class Refund {}");
      await _index!.CatchUpAsync();
      _context.Resolve("Refund").Count.Must().Be(1);
      await new OpenMessage(_context, "Invoice").RefreshAfter(() => File.WriteAllText(PathOf("Invoices.cs"), "class Invoice {}"),
                                                              ready: () => _context.Resolve("Invoice").Any());
   }

   [XF] public async Task disposing_the_index_ends_the_wait_without_an_update()
   {
      await WatchAsync(TimeSpan.FromMilliseconds(500));
      await File.WriteAllTextAsync(PathOf("Refunds.cs"), "class Refund {}");
      await Task.Delay(100);
      _index!.Dispose();
      var refreshes = _refreshes; // On a slow machine the wait can end before the disposal.
      await Task.Delay(600);
      _refreshes.Must().Be(refreshes);
   }

   public class with_the_default_interval : When_changes_wait_for_the_next_update
   {
      static readonly TimeSpan _default = new SourceIndexConfig([]).UpdateInterval;

      [XF] public async Task the_first_scan_starts_at_once()
      {
         _index = await SourceIndex.WatchAsync(_shop.Config with { UpdateInterval = _default });
         _context = _index.ForDirectory(_shop.Linked);
         var elapsed = Stopwatch.StartNew();
         while (!_context.Resolve("Order.Save").Any())
         {
            elapsed.Elapsed.Must().BeLessThan(TimeSpan.FromSeconds(10));
            await Task.Delay(10);
         }
      }

      [XF] public async Task a_new_class_waits_until_an_explicit_catch_up()
      {
         await WatchAsync(_default);
         await File.WriteAllTextAsync(PathOf("Refunds.cs"), "class Refund {}");
         await Task.Delay(300);
         _context.Resolve("Refund").Must().BeEmpty();

         await _index!.CatchUpAsync().WaitAsync(TimeSpan.FromSeconds(10));
         _context.Resolve("Refund").Count.Must().Be(1);
         _refreshes.Must().Be(1);
      }
   }

   static async Task<string[]> TextsIn(OpenMessage message) => (await message.LinksAsync()).Select(it => it.Text).ToArray();

   public ValueTask DisposeAsync()
   {
      _index?.Dispose();
      _shop.Dispose();
      return ValueTask.CompletedTask;
   }
}
