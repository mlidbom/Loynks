using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications;

public class When_changing_the_sname_filter_of_an_index
{
   static readonly SnameFilterConfig BothRules = new() { RequireCamelCaseForLowercase = true, RequirePascalCaseAtSentenceStart = true };
   const string Text = "Yes. When";

   public class that_watches_the_shop : When_changing_the_sname_filter_of_an_index, IAsyncLifetime
   {
      SourceIndex _index = null!;
      ILinkContext _context = null!;
      int _changes;
      int _changesOfAbsolutePaths;

      public async ValueTask InitializeAsync()
      {
         _index = await SourceIndex.WatchAsync(new SourceIndexConfig([new WatchFolderConfig(IndexedShop.Folder)]) { SnameFilter = BothRules });
         await _index.CatchUpAsync();
         _context = _index.ForDirectory(IndexedShop.Folder);
         _context.Changed += () => _changes++;
         _index.ForAbsolutePaths().Changed += () => _changesOfAbsolutePaths++;
      }

      [XF] public async Task the_filter_in_its_config_applies_from_the_start()
      {
         _index.SnameFilter.Must().Be(BothRules);
         (await _context.FindLinksAsync(Text)).Must().BeEmpty();
      }

      [XF] public async Task a_new_filter_applies_at_once_to_an_existing_context()
      {
         _index.SnameFilter = new();
         (await _context.FindLinksAsync(Text)).Single().Text.Must().Be("When");
      }

      [XF] public void only_views_that_link_symbols_are_told()
      {
         _index.SnameFilter = new();
         _changes.Must().Be(1);
         _changesOfAbsolutePaths.Must().Be(0);
      }

      [XF] public void an_equal_filter_changes_nothing()
      {
         _index.SnameFilter = BothRules with { };
         _changes.Must().Be(0);
      }

      public ValueTask DisposeAsync()
      {
         _index.Dispose();
         GC.SuppressFinalize(this);
         return ValueTask.CompletedTask;
      }
   }

   public class that_a_client_supplies : When_changing_the_sname_filter_of_an_index
   {
      [XF] public void its_views_are_told_once()
      {
         using var index = new InMemorySourceIndex();
         var changes = 0;
         index.ForDirectory(@"C:\Shop").Changed += () => changes++;
         index.SnameFilter = BothRules;
         index.SnameFilter = BothRules with { };
         changes.Must().Be(1);
      }
   }

   public class in_a_config : When_changing_the_sname_filter_of_an_index
   {
      readonly SourceIndexConfig _default = new([new(@"C:\Shop")]);

      [XF] public void configs_with_equal_filters_are_equal() =>
         (_default with { SnameFilter = BothRules }).Must().Be(_default with { SnameFilter = BothRules with { } });
      [XF] public void equal_configs_have_the_same_hash_code() =>
         (_default with { SnameFilter = BothRules }).GetHashCode().Must().Be((_default with { SnameFilter = BothRules with { } }).GetHashCode());
      [XF] public void configs_with_different_filters_are_not_equal() => _default.Equals(_default with { SnameFilter = BothRules }).Must().BeFalse();
   }
}
