using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

/// <summary>Only where a checkout begins changes. The files stay where they are, and all but one of them as they are.</summary>
public class When_a_folder_becomes_a_checkout_of_its_own : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _shop = new();
   SourceIndex _index = null!;
   ILinkContext _context = null!;
   OpenMessage _message = null!;

   string Outer => Path.Combine(_shop.Linked, "A.cs");
   string Purchasing => Path.Combine(_shop.Linked, "Shop.Purchasing");
   string EditedInside => Path.Combine(Purchasing, "Basket.cs");
   string UneditedInside => Path.Combine(Purchasing, "Quotes.cs");

   public async ValueTask InitializeAsync()
   {
      await _shop.CreateAsync();
      await File.WriteAllTextAsync(Outer, "namespace Shop.Purchasing { class Extra; } namespace Shop.Pricing { class Offer; }");
      var repository = Directory.CreateDirectory(_shop.OutsideBoth).FullName;
      await Git.Run(repository, "init", "--quiet");

      _index = await SourceIndex.WatchAsync(_shop.Config);
      await _index.CatchUpAsync();
      _context = _index.ForDirectory(_shop.Linked);
      _message = new OpenMessage(_context, "Shop.Purchasing Shop.Pricing");
   }

   [XF] public async Task its_namespaces_open_there_too_until_it_is_part_of_the_outer_checkout_again()
   {
      FilesOf("Shop.Purchasing").Must().SequenceEqual([Outer]);
      FilesOf("Shop.Pricing").Must().SequenceEqual([Outer]);

      await _message.RefreshAfter(() =>
      {
         File.AppendAllText(EditedInside, "class BasketLabel;");
         MoveRepository(_shop.OutsideBoth, Purchasing);
      }, () => FilesOf("Shop.Pricing").Length == 2);
      FilesOf("Shop.Purchasing").Must().ContainExactlyInAnyOrder([Outer, EditedInside]);
      FilesOf("Shop.Pricing").Must().ContainExactlyInAnyOrder([Outer, UneditedInside]);

      await _message.RefreshAfter(() => MoveRepository(Purchasing, _shop.OutsideBoth), () => FilesOf("Shop.Pricing").Length == 1);
      FilesOf("Shop.Purchasing").Must().SequenceEqual([Outer]);
      FilesOf("Shop.Pricing").Must().SequenceEqual([Outer]);
   }

   string[] FilesOf(string fname) => [.. _context.Resolve(fname).Select(it => it.FilePath)];

   static void MoveRepository(string from, string to) => Directory.Move(Path.Combine(from, ".git"), Path.Combine(to, ".git"));

   public ValueTask DisposeAsync()
   {
      _index.Dispose();
      _shop.Dispose();
      GC.SuppressFinalize(this);
      return ValueTask.CompletedTask;
   }
}
