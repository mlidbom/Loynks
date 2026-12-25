using Compze.Must;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Loynks.Specifications.Searching;

public class When_searching_an_index_that_the_client_supplies : IDisposable
{
   const string Root = @"C:\Shop";
   const string OtherWorktree = @"D:\Worktrees\Shop";
   const string Till = @"C:\Shop\Sales\Till.cs";
   readonly InMemorySourceIndex _index = new();
   ILinkContext Context => _index.ForDirectory(Root);

   [XF] public async Task types_come_before_members_and_members_before_namespaces_even_when_their_names_are_longer()
   {
      _index.AddType("Shop.SavedReceipts", Till, line: 3);
      _index.AddMethod("Shop.Till.SaveAll", Till, line: 7);
      _index.AddType("Save.Drawer", Till, line: 9);
      (await Context.SearchSymbolsAsync("sav", 10)).Hits.Select(it => it.Fname).Must().SequenceEqual(
         ["Shop.SavedReceipts", "Shop.Till.SaveAll", "Save"]);
   }

   [XF] public async Task a_deeply_nested_type_is_qualified_by_all_the_types_around_it()
   {
      _index.AddType("Shop.Till", Till, line: 3);
      _index.AddSymbol("Shop.Till.Drawer", Till, new LinkKind.Symbol.Type.Class(), new FilePosition(4), declaringNamespace: "Shop");
      _index.AddSymbol("Shop.Till.Drawer.Slot", Till, new LinkKind.Symbol.Type.Class(), new FilePosition(5), declaringNamespace: "Shop");
      _index.AddMethod("Shop.Till.Drawer.Slot.Fill", Till, line: 6);
      (await Context.SearchSymbolsAsync("Slot", 10)).Hits.Single().Reference.Must().Be("Till.Drawer.Slot");
      (await Context.SearchSymbolsAsync("Fill", 10)).Hits.Single().Reference.Must().Be("Slot.Fill");
   }

   [XF] public async Task a_qname_that_is_also_a_filename_gets_more_of_the_namespace()
   {
      _index.AddMethod("Shop.Till.Settings.Json", Till, line: 7);
      _index.AddFile(@"C:\Shop\settings.json");
      (await Context.SearchSymbolsAsync("Json", 10)).Hits.Single().Reference.Must().Be("Till.Settings.Json");
   }

   [XF] public async Task an_fname_that_ends_another_fname_is_the_whole_reference()
   {
      _index.AddMethod("Till.Open", Till, line: 7);
      _index.AddMethod("Shop.Till.Open", Till, line: 12);
      (await Context.SearchSymbolsAsync("Open", 10)).Hits.Select(it => it.Reference).Must().SequenceEqual(["Till.Open", "Shop.Till.Open"]);
   }

   [XF] public async Task a_file_in_two_worktrees_of_a_supplied_repository_is_one_hit()
   {
      _index.AddRepository(Root, OtherWorktree);
      _index.AddFile(@"C:\Shop\Sales\Terms.md");
      _index.AddFile(@"D:\Worktrees\Shop\Sales\Terms.md");
      var hit = (await Context.SearchFilesAsync("terms", 10)).Hits.Single();
      hit.Places.Select(it => (it.Root, it.IsLocal)).Must().SequenceEqual([(Root, true), (OtherWorktree, false)]);
   }

   [XF] public async Task a_folder_that_only_one_worktree_is_in_still_finds_the_copies_in_the_others()
   {
      const string nested = @"C:\Shop\worktrees\pricing";
      _index.AddRepository(Root, nested, OtherWorktree);
      foreach (var worktree in new[] { Root, nested, OtherWorktree }) _index.AddFile(Path.Combine(worktree, "Sales", "Terms.md"));
      var hit = (await Context.SearchFilesAsync("pricing/terms", 10)).Hits.Single();
      hit.Places.Select(it => (it.Root, it.IsLocal)).Must().SequenceEqual([(Root, true), (nested, true), (OtherWorktree, false)]);
   }

   [XF] public async Task the_worktrees_can_be_supplied_after_the_files_and_the_view_is_refreshed()
   {
      _index.AddFile(@"C:\Shop\Sales\Terms.md");
      _index.AddFile(@"D:\Worktrees\Shop\Sales\Terms.md");
      var context = Context;
      var refreshes = 0;
      context.Changed += () => refreshes++;
      (await context.SearchFilesAsync("terms", 10)).TotalCount.Must().Be(2);
      _index.AddRepository(Root, OtherWorktree);
      (await context.SearchFilesAsync("terms", 10)).TotalCount.Must().Be(1);
      refreshes.Must().Be(1);
   }

   [XF] public async Task files_outside_every_repository_are_separate_hits()
   {
      _index.AddFile(@"C:\Shop\Sales\Terms.md");
      _index.AddFile(@"D:\Notes\Terms.md");
      (await Context.SearchFilesAsync("terms", 10)).Hits.Select(it => it.IsLocal).Must().SequenceEqual([true, false]);
   }

   [XF] public async Task a_removed_file_is_no_longer_found()
   {
      _index.AddMethod("Shop.Till.Open", Till, line: 7);
      _index.RemoveFile(Till);
      (await Context.SearchFilesAsync("Till", 10)).Hits.Must().BeEmpty();
      (await Context.SearchSymbolsAsync("Open", 10)).Hits.Must().BeEmpty();
   }

   [XF] public async Task a_context_for_absolute_paths_finds_nothing_since_no_reference_links_there()
   {
      _index.AddMethod("Shop.Till.Open", Till, line: 7);
      var context = _index.ForAbsolutePaths();
      (await context.SearchFilesAsync("Till", 10)).Must().DeepEqual(new SearchResult([], 0));
      (await context.SearchSymbolsAsync("Open", 10)).Must().DeepEqual(new SearchResult([], 0));
   }

   [XF] public async Task punctuation_alone_matches_only_names_that_start_with_it()
   {
      _index.AddSymbol("Shop.Till._cash", Till, new LinkKind.Symbol.Member.Field(), new FilePosition(5));
      _index.AddMethod("Shop.Till.Open", Till, line: 7);
      (await Context.SearchSymbolsAsync("_", 10)).Hits.Select(it => it.Reference).Must().SequenceEqual(["Till._cash"]);
   }

   [XF] public async Task a_long_name_with_repeated_words_does_not_hold_up_the_search()
   {
      _index.AddMethod("Shop.Till." + string.Concat(Enumerable.Repeat("A", 60).Select(it => it + "a")), Till, line: 7);
      var search = Context.SearchSymbolsAsync(new string('a', 40) + "b", 10).AsTask();
      (await search.WaitAsync(TimeSpan.FromSeconds(10))).Hits.Must().BeEmpty();
   }

   [XF] public void a_negative_number_of_hits_is_refused() =>
      Invoking(() => Context.SearchFilesAsync("Till", -1)).Must().Throw<ArgumentOutOfRangeException>();

   [XF] public async Task a_cancelled_search_is_cancelled() =>
      await InvokingAsync(async () => await Context.SearchFilesAsync("Till", 10, new CancellationToken(canceled: true)))
         .Must().ThrowAsync<OperationCanceledException>();

   public void Dispose()
   {
      _index.Dispose();
      GC.SuppressFinalize(this);
   }
}
