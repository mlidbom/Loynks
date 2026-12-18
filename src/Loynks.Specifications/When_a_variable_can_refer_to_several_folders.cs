using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public class When_a_variable_can_refer_to_several_folders
{
   const string First = @"C:\Aigent";
   const string Second = @"C:\Shared";
   const string Third = @"C:\User";
   const string FirstLog = First + @"\trace.log";
   const string LastLog = Third + @"\trace.log";
   const string Reference = @"%TEMP%\trace.log";

   [XF] public void the_default_preserves_ambiguity_and_captures_a_copy()
   {
      using var index = new InMemorySourceIndex();
      index.AddFile(FirstLog);
      index.AddFile(LastLog);
      var original = index.ForAbsolutePaths(new Dictionary<string, string> { ["TEMP"] = Second });
      var folders = new List<string> { First, Second, Third, First };
      var expanded = original.WithVariable("temp", folders);
      folders.Clear();
      expanded.Resolve(Reference).Select(it => it.FilePath).Must().ContainExactlyInAnyOrder([FirstLog, LastLog]);
      original.Resolve(Reference).Must().BeEmpty();
   }

   [XF] public async Task an_explicit_priority_uses_the_first_existing_file_for_each_spelling()
   {
      using var index = new InMemorySourceIndex();
      var context = index.ForDirectory(Second)
                         .WithVariable("TEMP", [First, Second, Third], VariableResolution.FirstExisting)
                         .WithVariable("TMP", [Third, First], VariableResolution.FirstExisting);
      index.AddFile(LastLog);
      const string message = @"%TEMP%\trace.log /tmp/trace.log $env:TEMP\trace.log $TMP/trace.log";
      var links = (await context.LocalLinksInAsync(message)).Select(it => it.Link).ToArray();
      links.Select(it => it.Resolve().Single().FilePath).Must().SequenceEqual([LastLog, LastLog, LastLog, LastLog]);
      index.AddFile(FirstLog);
      links.Select(it => it.Resolve().Single().FilePath).Must().SequenceEqual([FirstLog, FirstLog, FirstLog, LastLog]);
      index.RemoveFile(FirstLog);
      index.RemoveFile(LastLog);
      links.SelectMany(it => it.Resolve()).Must().BeEmpty();
   }

   [XF] public async Task a_live_check_can_fall_back_after_the_original_file_disappears()
   {
      using var folders = new Worktrees.TemporaryShopWorktrees();
      var first = Directory.CreateDirectory(folders.Main);
      var third = Directory.CreateDirectory(folders.Linked);
      var file = Path.Combine(first.FullName, "trace.log");
      var fallback = Path.Combine(third.FullName, "trace.log");
      await File.WriteAllTextAsync(file, "first");
      await File.WriteAllTextAsync(fallback, "last");
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([]));
      var context = index.ForAbsolutePaths().WithVariable("TEMP", [first.FullName, folders.OutsideBoth, third.FullName],
                                                         VariableResolution.FirstExisting);
      await context.LocalLinksInAsync(Reference);
      await index.CatchUpAsync();
      var link = (await context.LocalLinksInAsync(Reference)).Single().Link;
      link.Resolve().Single().FilePath.Must().Be(file);
      File.Delete(file);
      await index.CatchUpAsync();
      link.Resolve().Single().FilePath.Must().Be(fallback);
      context.Resolve(link.Text).Single().Must().Be(link.Resolve().Single());
   }
}
