using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public class When_a_message_mentions_sibling_files
{
   const string Before = @"C:\Shots\before.png";
   const string After = @"C:\Shots\after.png";
   const string OtherBefore = @"C:\Others\before.png";
   const string OtherAfter = @"C:\Others\after.png";

   [XF] public async Task the_bare_filename_can_come_first_and_on_another_line()
   {
      using var supplied = Pictures();
      var context = supplied.ForAbsolutePaths();
      var text = "after.png is new\nbeside " + Before;
      var links = await context.LocalLinksInAsync(text);
      links.Select(it => text[it.Range]).Must().SequenceEqual(["after.png", Before]);
      links.First().Link.Resolve().Single().FilePath.Must().Be(After);
      context.Resolve("after.png").Must().BeEmpty();
      (await context.LocalLinksInAsync("after.png")).Must().BeEmpty();
   }

   [XF] public async Task a_path_that_names_the_folder_is_enough()
   {
      using var supplied = new InMemorySourceIndex();
      supplied.AddFile(After);
      var links = await supplied.ForAbsolutePaths().LocalLinksInAsync(@"C:\Shots\ holds after.png");
      links.Single().Link.Resolve().Single().FilePath.Must().Be(After);
   }

   [XF] public async Task two_messages_keep_their_own_folder_on_click()
   {
      using var supplied = Pictures();
      var context = supplied.ForAbsolutePaths();
      var first = (await context.LocalLinksInAsync(Before + ", after.png")).Last().Link;
      var second = (await context.LocalLinksInAsync(OtherBefore + ", after.png")).Last().Link;
      first.Resolve().Single().FilePath.Must().Be(After);
      second.Resolve().Single().FilePath.Must().Be(OtherAfter);
      supplied.RemoveFile(After);
      first.Resolve().Must().BeEmpty();
      second.Resolve().Single().FilePath.Must().Be(OtherAfter);
   }

   [XF] public async Task every_matching_folder_in_the_same_message_is_offered_once()
   {
      using var supplied = Pictures();
      var links = await supplied.ForAbsolutePaths().LocalLinksInAsync($"{Before}, {OtherBefore}, {Before} and after.png:2.");
      var expected = new[] { After, OtherAfter };
      var destinations = links.Last().Link.Resolve();
      destinations.Select(it => it.FilePath).Must().ContainExactlyInAnyOrder(expected);
      destinations.Select(it => it.Position).Distinct().Single().Must().Be(new FilePosition(2));
   }

   [XF] public async Task the_matching_folders_are_offered_in_the_order_of_the_message()
   {
      using var supplied = Pictures();
      foreach (var text in new[] { $"{Before}, {OtherBefore} and after.png", $"after.png is in {Before} and {OtherBefore}" })
         (await supplied.ForAbsolutePaths().LocalLinksInAsync(text)).Single(it => it.Link.Text == "after.png").Link
            .Resolve().Select(it => it.FilePath).Must().SequenceEqual([After, OtherAfter]);
      (await supplied.ForAbsolutePaths().LocalLinksInAsync($"{OtherBefore}, {Before} and after.png")).Last().Link
         .Resolve().Select(it => it.FilePath).Must().SequenceEqual([OtherAfter, After]);
   }

   [XF] public async Task the_same_link_sees_a_sibling_added_in_another_folder_from_its_message()
   {
      using var supplied = Pictures();
      supplied.RemoveFile(OtherAfter);
      var links = await supplied.ForAbsolutePaths().LocalLinksInAsync($"{Before}, {OtherBefore} and after.png");
      var link = links.Last().Link;
      link.Resolve().Single().FilePath.Must().Be(After);
      supplied.AddFile(OtherAfter);
      link.Resolve().Select(it => it.FilePath).Must().ContainExactlyInAnyOrder([After, OtherAfter]);
   }

   [XF] public async Task only_an_existing_anchor_and_a_filename_with_an_extension_can_supply_a_match()
   {
      using var supplied = Pictures();
      supplied.AddFile(@"C:\Shots\LICENSE");
      var context = supplied.ForAbsolutePaths();
      (await context.LocalLinksInAsync(@"C:\Shots\absent.png after.png")).Must().BeEmpty();
      (await context.LocalLinksInAsync(Before + " LICENSE")).Single().Link.Text.Must().Be(Before);
   }

   [XF] public async Task a_local_file_already_in_scope_keeps_its_meaning()
   {
      using var supplied = Pictures();
      supplied.AddFile(@"C:\Shop\after.png");
      var context = supplied.ForDirectory(@"C:\Shop");
      var links = await context.LocalLinksInAsync(Before + " and after.png");
      links.Last().Link.Resolve().Single().FilePath.Must().Be(@"C:\Shop\after.png");
   }

   [XF] public async Task a_single_catch_up_covers_a_live_sibling_check_with_a_variable()
   {
      using var tree = new Worktrees.TemporaryShopWorktrees();
      var folder = Directory.CreateDirectory(tree.OutsideBoth).FullName;
      await File.WriteAllTextAsync(Path.Combine(folder, "before.png"), "before");
      var after = Path.Combine(folder, "after.png");
      await File.WriteAllTextAsync(after, "after");
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([]));
      var context = index.ForAbsolutePaths(new Dictionary<string, string> { ["LOCALAPPDATA"] = folder });
      const string message = @"Picture: %LOCALAPPDATA%\before.png, another view, after.png.";
      await context.LocalLinksInAsync(message);
      await index.CatchUpAsync();
      var links = await context.LocalLinksInAsync(message);
      links.Select(it => it.Link.Text).Must().SequenceEqual([@"%LOCALAPPDATA%\before.png", "after.png"]);
      links.Last().Link.Resolve().Single().FilePath.Must().Be(after);
   }

   static InMemorySourceIndex Pictures()
   {
      var index = new InMemorySourceIndex();
      foreach (var file in new[] { Before, After, OtherBefore, OtherAfter }) index.AddFile(file);
      return index;
   }
}
