using Compze.Must;
using Compze.xUnitBDD;
using Loynks.Specifications.Worktrees;
using Xunit;

namespace Loynks.Specifications;

public class When_a_message_mentions_an_external_folder : IAsyncLifetime
{
   readonly TemporaryShopWorktrees _temporary = new();
   SourceIndex? _started;
   SourceIndex Index => _started!;
   ILinkContext _context = null!;
   string Shots => Path.Combine(_temporary.OutsideBoth, "Fix this. Now", "shots (new)");
   string After => Path.Combine(Shots, "after.png");

   public async ValueTask InitializeAsync()
   {
      _started = await SourceIndex.WatchAsync(new SourceIndexConfig([]));
      _context = Index.ForAbsolutePaths();
   }

   [XF] public async Task a_single_catch_up_covers_the_folder_and_the_files_in_it()
   {
      await CreateAsync(After);
      foreach (var text in new[] { $"The pictures are in `{Shots}`. See after.png:2.", $"See after.png:2\nin {Path.Combine(Shots, "before.png")}" })
      {
         await _context.LocalLinksInAsync(text);
         await Index.CatchUpAsync();
      }

      var link = (await _context.LocalLinksInAsync($"`{Shots}` has after.png:2.")).Single().Link;
      link.Text.Must().Be("after.png:2");
      link.Resolve().Single().Must().Be(new Destination(new LinkKind.File(), After, new FilePosition(2), null));
   }

   [XF] public async Task prose_with_a_comma_after_the_folder_does_not_hide_it()
   {
      var folder = Path.Combine(_temporary.OutsideBoth, "Shots");
      var file = Path.Combine(folder, "after.png");
      await CreateAsync(file);
      var text = $"In {folder}, as you asked, after.png is new.";
      await _context.LocalLinksInAsync(text);
      await Index.CatchUpAsync();
      (await _context.LocalLinksInAsync(text)).Single().Link.Resolve().Single().FilePath.Must().Be(file);
   }

   [XF] public async Task messages_that_ask_for_different_files_before_the_folder_is_checked_each_get_their_own()
   {
      var before = Path.Combine(Shots, "before.png");
      await CreateAsync(After);
      await CreateAsync(before);
      await _context.LocalLinksInAsync($"`{Shots}` has after.png.");
      await _context.LocalLinksInAsync($"`{Shots}` has before.png.");
      await Index.CatchUpAsync();
      (await _context.LocalLinksInAsync($"`{Shots}` has after.png.")).Single().Link.Resolve().Single().FilePath.Must().Be(After);
      (await _context.LocalLinksInAsync($"`{Shots}` has before.png.")).Single().Link.Resolve().Single().FilePath.Must().Be(before);
   }

   [XF] public async Task a_file_that_already_links_by_its_full_path_links_by_its_filename_at_once()
   {
      await CreateAsync(After);
      await _context.LocalLinksInAsync($"`{After}`");
      await Index.CatchUpAsync();
      await OnlyLinksToAsync(After, $"`{Shots}` has after.png.");
   }

   [XF] public async Task one_catch_up_finds_a_file_that_was_created_after_the_message_was_shown()
   {
      Directory.CreateDirectory(Shots);
      var text = $"`{Shots}` has after.png and other.png.";
      await _context.LocalLinksInAsync(text);
      await Index.CatchUpAsync();
      (await _context.LocalLinksInAsync(text)).Must().BeEmpty();
      await Index.CatchUpAsync();
      await CreateAsync(After);
      await Index.CatchUpAsync();
      await OnlyLinksToAsync(After, text);
   }

   [XF] public async Task one_catch_up_finds_the_file_when_its_folder_was_missing_too_and_later_that_both_are_gone()
   {
      var text = $"`{Shots}` has after.png and other.png.";
      await _context.LocalLinksInAsync(text);
      await Index.CatchUpAsync();
      await CreateAsync(After);
      await Index.CatchUpAsync();
      await OnlyLinksToAsync(After, text);

      Directory.Delete(Shots, recursive: true);
      await Index.CatchUpAsync();
      (await _context.LocalLinksInAsync(text)).Must().BeEmpty();
   }

   [XF] public async Task a_view_is_told_of_its_file_although_another_view_was_the_first_to_ask_about_the_new_folder()
   {
      var first = new OpenMessage(_context, $"`{Shots}` has before.png and other.png.");
      var second = new OpenMessage(_context, $"`{Shots}` has after.png and other.png.");
      await first.LinksAsync();
      await second.LinksAsync();
      await Index.CatchUpAsync();
      await CreateAsync(After);
      await first.LinksAsync();
      await Index.CatchUpAsync();
      (await second.LinksAsync()).Single().Resolve().Single().FilePath.Must().Be(After);
   }

   [XF] public async Task a_saved_link_offers_a_file_that_was_created_later_in_another_folder_of_the_message()
   {
      var older = Path.Combine(_temporary.OutsideBoth, "Older");
      await CreateAsync(After);
      var text = $"`{older}` and `{Shots}` have after.png.";
      await _context.LocalLinksInAsync(text);
      await Index.CatchUpAsync();
      var link = (await _context.LocalLinksInAsync(text)).Single().Link;
      link.Resolve().Single().FilePath.Must().Be(After);

      var added = Path.Combine(older, "after.png");
      await CreateAsync(added);
      await Index.CatchUpAsync();
      link.Resolve().Select(it => it.FilePath).Must().SequenceEqual([added, After]);
   }

   [XF] public async Task an_open_view_follows_the_file_without_an_explicit_wait()
   {
      var message = new OpenMessage(_context, $"`{Shots}` has after.png and other.png.");
      (await message.LinksAsync()).Must().BeEmpty();
      await Index.CatchUpAsync();
      await CreateAsync(After);
      var links = await message.RefreshAfterAsync(message.LinksAsync, () => true);
      links.Single().Resolve().Single().FilePath.Must().Be(After);

      await Index.CatchUpAsync(); // Otherwise a check that is still running can tell of the deletion before the view listens again.
      Directory.Delete(Shots, recursive: true);
      (await message.RefreshAfterAsync(message.LinksAsync, () => true)).Must().BeEmpty();
   }

   async Task OnlyLinksToAsync(string path, string text) =>
      (await _context.LocalLinksInAsync(text)).Single().Link.Resolve().Single().FilePath.Must().Be(path);

   static async Task CreateAsync(string path)
   {
      Directory.CreateDirectory(Path.GetDirectoryName(path)!);
      await File.WriteAllTextAsync(path, "Picture");
   }

   public ValueTask DisposeAsync()
   {
      _started?.Dispose();
      _temporary.Dispose();
      return ValueTask.CompletedTask;
   }
}
