using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_a_message_mentions_files_outside_the_watched_folders : IAsyncLifetime
{
   const string Reference = @"%TEMP%\trace.log";
   readonly TemporaryShopWorktrees _shop = new();
   SourceIndex? _started;
   SourceIndex Index => _started!;
   ILinkContext _context = null!;
   string Trace => Path.Combine(_shop.OutsideBoth, "trace.log");

   public async ValueTask InitializeAsync()
   {
      await _shop.CreateAsync();
      Directory.CreateDirectory(_shop.OutsideBoth);
      await File.WriteAllTextAsync(Trace, "First message");
      _started = await SourceIndex.WatchAsync(_shop.Config);
      await Index.CatchUpAsync();
      _context = Index.ForDirectory(_shop.Main, new Dictionary<string, string> { ["TEMP"] = _shop.OutsideBoth });
   }

   [XF] public async Task a_newly_confirmed_path_asks_the_view_to_refresh()
   {
      var message = new OpenMessage(_context, "Read " + Reference + ".");
      var links = await message.RefreshAfter(() => _context.Resolve(Reference).Must().BeEmpty(),
                                             () => _context.Resolve(Reference).Count == 1);
      links.Single().Text.Must().Be(Reference);
      links.Single().Resolve().Single().Must().Be(new Destination(new LinkKind.File(), Trace, null, null));
   }

   [XF] public async Task two_views_of_the_same_checkout_keep_their_own_temporary_folders()
   {
      var other = Directory.CreateDirectory(Path.Combine(_shop.OutsideBoth, "other")).FullName;
      var second = Path.Combine(other, "trace.log");
      await File.WriteAllTextAsync(second, "Second message");
      var variables = new Dictionary<string, string> { ["temp"] = other };
      var context = Index.ForDirectory(_shop.Main, variables);
      variables.Clear();

      await _context.LocalLinksInAsync(Reference);
      await context.LocalLinksInAsync(Reference);
      await Index.CatchUpAsync();
      _context.Resolve(Reference).Single().FilePath.Must().Be(Trace);
      context.Resolve(Reference).Single().FilePath.Must().Be(second);
   }

   [XF] public async Task a_full_path_does_not_make_its_filename_searchable()
   {
      _context.Resolve(Trace);
      await Index.CatchUpAsync();
      var links = await _context.LocalLinksInAsync($"Read {Trace}, then trace.log.");
      links.Single().Link.Resolve().Single().FilePath.Must().Be(Trace);
      _context.Resolve("trace.log").Must().BeEmpty();
   }

   [XF] public async Task missing_files_and_directories_do_not_link()
   {
      const string text = @"%TEMP%\absent.log";
      await _context.LocalLinksInAsync(text);
      _context.Resolve(_shop.OutsideBoth);
      await Index.CatchUpAsync();
      (await _context.LocalLinksInAsync(text)).Must().BeEmpty();
      _context.Resolve(_shop.OutsideBoth).Must().BeEmpty();
   }

   [XF] public async Task catching_up_rechecks_the_file_even_when_it_was_previously_missing()
   {
      _context.Resolve(Trace);
      await Index.CatchUpAsync();
      var reference = (await _context.FindLinksAsync(Trace)).Single();
      var original = reference.LocalLinks.Single().Link;
      var match = reference.ResolveAll().Single();
      match.Root.Must().BeNull();
      match.IsLocal.Must().BeFalse();
      match.Destinations.Single().FilePath.Must().Be(Trace);
      File.Delete(Trace);
      await Index.CatchUpAsync();
      original.Resolve().Must().BeEmpty();
      reference.ResolveAll().Must().BeEmpty();
      await File.WriteAllTextAsync(Trace, "Recreated");
      await Index.CatchUpAsync();
      original.Resolve().Single().FilePath.Must().Be(Trace);
   }

   [XF] public async Task another_lookup_can_discover_a_file_created_after_a_miss_without_an_explicit_wait()
   {
      File.Delete(Trace);
      _context.Resolve(Reference);
      await Index.CatchUpAsync();
      await File.WriteAllTextAsync(Trace, "Now present");
      var message = new OpenMessage(_context, Reference);
      var links = await message.RefreshAfter(() => _context.Resolve(Reference),
                                             () => _context.Resolve(Reference).Count == 1);
      links.Single().Resolve().Single().FilePath.Must().Be(Trace);
   }

   [XF] public async Task clicking_a_saved_link_can_discover_a_deletion_without_an_explicit_wait()
   {
      var message = new OpenMessage(_context, Reference);
      await message.LinksAsync();
      await Index.CatchUpAsync();
      var original = (await message.LinksAsync()).Single();
      await Index.CatchUpAsync();
      File.Delete(Trace);
      var refreshed = await message.RefreshAfter(() => original.Resolve(), () => original.Resolve().Count == 0);
      refreshed.Must().BeEmpty();
   }

   [XF] public async Task spaces_are_preserved_even_outside_the_index()
   {
      var folder = Directory.CreateDirectory(Path.Combine(_shop.OutsideBoth, "Log Files"));
      var log = Path.Combine(folder.FullName, "Build one.log");
      await File.WriteAllTextAsync(log, "Outside");
      var message = new OpenMessage(_context, $"Read {log}, then \"%TEMP%\\Log Files\\Build one.log\".");
      await message.LinksAsync();
      await Index.CatchUpAsync();
      var links = await message.LinksAsync();
      links.Select(it => it.Text).Must().SequenceEqual([log, @"%TEMP%\Log Files\Build one.log"]);
      links.Select(it => it.Resolve().Single().FilePath).Distinct().Single().Must().Be(log);
   }

   [XF] public async Task the_background_check_receives_only_the_path()
   {
      const string text = Reference + ":7:16";
      await _context.LocalLinksInAsync(text);
      await Index.CatchUpAsync();
      var link = (await _context.LocalLinksInAsync(text)).Single().Link;
      link.Text.Must().Be(text);
      link.Resolve().Single().Must().Be(new Destination(new LinkKind.File(), Trace, new FilePosition(7, 16), null));
      _context.Resolve(text).Single().Must().Be(link.Resolve().Single());
   }

   [XF] public async Task shell_and_file_uri_spellings_keep_the_original_text()
   {
      var forward = Trace.Replace('\\', '/');
      var context = Index.ForDirectory(_shop.Main, new Dictionary<string, string>
      {
         ["HOME"] = _shop.OutsideBoth, ["TEMP"] = _shop.OutsideBoth
      });
      string[] spellings = [forward, "file:///" + forward, "/" + forward[0] + forward[2..],
                            @"$env:TEMP\trace.log", "$HOME/trace.log", "~/trace.log", "/tmp/trace.log"];
      var text = string.Join(", ", spellings);
      await context.LocalLinksInAsync(text);
      await Index.CatchUpAsync();
      var links = await context.LocalLinksInAsync(text);
      links.Select(it => it.Link.Text).Must().SequenceEqual(spellings);
      links.Select(it => it.Link.Resolve().Single().FilePath).Distinct().Single().Must().Be(Trace);
   }

   public ValueTask DisposeAsync()
   {
      _started?.Dispose();
      _shop.Dispose();
      return ValueTask.CompletedTask;
   }
}
