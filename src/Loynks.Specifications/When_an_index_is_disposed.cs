using System.Runtime.CompilerServices;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;
using static Compze.Must.MustActions;

namespace Loynks.Specifications;

/// <summary>A client can still reference the index and everything it got from it, such as in a view that is hidden.</summary>
public class When_an_index_is_disposed : IAsyncLifetime
{
   SourceIndex _index = null!;
   ILinkContext _context = null!;
   IReadOnlyList<IReference> _references = null!;
   SearchResult _symbols = null!;
   SearchResult _files = null!;
   ObservedObject _readFile = null!;
   ObservedObject _view = null!;

   public async ValueTask InitializeAsync()
   {
      _index = await SourceIndex.WatchAsync(new SourceIndexConfig([new WatchFolderConfig(IndexedShop.Folder)]));
      await _index.CatchUpAsync();
      _context = _index.ForDirectory(IndexedShop.Folder);
      _references = await _context.FindLinksAsync("See Order.Save in Purchases.cs.");
      _references.Count.Must().Be(2);
      _symbols = await _context.SearchSymbolsAsync("Order", maxHits: 10);
      _symbols.Hits.Must().NotBeEmpty();
      _files = await _context.SearchFilesAsync("Purchases", maxHits: 10);
      _files.Hits.Must().NotBeEmpty();
      _context.Changed += Refresh;
      _view = OpenView(_context);

      _readFile = ObserveReadFile(_context);
      _readFile.IsReferenced.Must().BeTrue(); // By the index. Otherwise its release would tell nothing about the index.
      DisposeIndex();
   }

   protected virtual void DisposeIndex() => _index.Dispose();

   /// <summary>A lookup returns the very object that the index has for a file, so it stays in memory for as long as what the index read.</summary>
   [MethodImpl(MethodImplOptions.NoInlining)] // The caller would otherwise have a reference of its own.
   static ObservedObject ObserveReadFile(ILinkContext context) => new(context.Resolve("Pricing.cs").Single());

   [MethodImpl(MethodImplOptions.NoInlining)]
   static ObservedObject OpenView(ILinkContext context)
   {
      var view = new object();
      context.Changed += () => GC.KeepAlive(view);
      return new ObservedObject(view);
   }

   static void Refresh() {}

   [XF] public Task every_lookup_throws() => EveryLookupThrowsAsync();
   [XF] public Task what_it_read_is_released_while_the_client_references_the_index_and_what_it_got_from_it() => WhatItReadIsReleasedAsync();

   [XF] public async Task a_view_that_listened_for_changes_is_released()
   {
      (await _view.IsReleasedAsync()).Must().BeTrue();
      GC.KeepAlive(_context);
   }

   [XF] public void a_view_can_still_stop_listening_for_changes() => _context.Changed -= Refresh;

   [XF] public void disposing_it_again_does_nothing() => _index.Dispose();

   public class while_it_catches_up : When_an_index_is_disposed
   {
      Task _catchUp = null!;

      protected override void DisposeIndex()
      {
         _catchUp = _index.CatchUpAsync();
         _index.Dispose();
      }

      [XF] public async Task the_catch_up_completes_or_is_cancelled()
      {
         await _catchUp.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
         _catchUp.Status.Must(it => it == TaskStatus.RanToCompletion || it == TaskStatus.Canceled);
      }

      [XF] public Task every_lookup_throws_at_once() => EveryLookupThrowsAsync();
      [XF] public Task what_it_read_is_released_once_the_catch_up_ends() => WhatItReadIsReleasedAsync();
   }

   async Task EveryLookupThrowsAsync()
   {
      Invoking(() => _context.Resolve("Order.Save")).Must().Throw<ObjectDisposedException>();
      Invoking(() => _references[0].LocalLinks[0].Link.Resolve()).Must().Throw<ObjectDisposedException>();
      Invoking(() => _references[0].ResolveAll()).Must().Throw<ObjectDisposedException>();
      Invoking(() => _index.GetDiagnostics()).Must().Throw<ObjectDisposedException>();
      Invoking(() => _index.ForDirectory(IndexedShop.Folder)).Must().Throw<ObjectDisposedException>();
      Invoking(() => _index.ForAbsolutePaths()).Must().Throw<ObjectDisposedException>();
      await InvokingAsync(async () => await _context.FindLinksAsync("Order.Save")).Must().ThrowAsync<ObjectDisposedException>();
      await InvokingAsync(async () => await _context.SearchFilesAsync("Order", 1)).Must().ThrowAsync<ObjectDisposedException>();
      await InvokingAsync(async () => await _context.SearchSymbolsAsync("Order", 1)).Must().ThrowAsync<ObjectDisposedException>();
      await InvokingAsync(async () => await _index.CatchUpAsync()).Must().ThrowAsync<ObjectDisposedException>();
   }

   async Task WhatItReadIsReleasedAsync()
   {
      (await _readFile.IsReleasedAsync()).Must().BeTrue();
      GC.KeepAlive(_index);
      GC.KeepAlive(_context);
      GC.KeepAlive(_references);
      GC.KeepAlive(_symbols);
      GC.KeepAlive(_files);
   }

   public ValueTask DisposeAsync()
   {
      _index.Dispose();
      GC.SuppressFinalize(this);
      return ValueTask.CompletedTask;
   }
}
