using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public class When_a_path_has_punctuation_in_its_names : IDisposable
{
   const string Root = @"C:\Shop";

   static readonly string[] FolderNames =
   [
      "Many words still link. Bug_", "can't read (a, b) - c", "Support Threading 0.31 and 0.32", "Fix it, please! Now",
      "a--b", "wait...what", "C#", "ICodex{TCodex}", "(yet) another", "@types", "`Order` & 100% [more]", "50° å, ö"
   ];

   static readonly string[] Filenames =
      ["ICodexFixture{TCodex}.cs", "a - b.md", "a--b.md", "Terms (old).md", "Terms, 2nd draft. Final.md", "can't.md"];

   readonly InMemorySourceIndex _index = new();

   [XF] public async Task a_full_path_links_as_a_whole_without_quotes_in_prose()
   {
      foreach (var path in FolderNames.Select(it => $@"{Root}\{it}\src\Shop Docs\Order.cs"))
      {
         _index.AddFile(path);
         foreach (var text in new[] { $"Read {path}, then continue.", $"Read {path}. Then continue.", $"({path})", path })
            await MustHaveOnlyLink(text, path, path);
      }
   }

   [XF] public async Task a_full_path_links_as_a_whole_in_quotes()
   {
      foreach (var path in FolderNames.Select(it => $@"{Root}\{it}\Order.cs"))
      {
         _index.AddFile(path);
         foreach (var text in new[] { $"Read \"{path}\".", $"Read '{path}'.", $"Read `{path}`." })
            await MustHaveOnlyLink(text, path, path);
      }
   }

   [XF] public async Task the_position_after_a_full_path_belongs_to_the_link()
   {
      foreach (var path in FolderNames.Select(it => $@"{Root}\{it}\Order.cs"))
      {
         _index.AddFile(path);
         await MustHaveOnlyLink($"{path}(7,16): error CS1002", path + "(7,16)", path);
         await MustHaveOnlyLink($"See {path}:7.", path + ":7", path);
      }
   }

   [XF] public async Task a_path_from_a_folder_with_punctuation_inside_it_links_as_a_whole()
   {
      foreach (var name in FolderNames.Where(StartsWithWord))
      {
         _index.AddFile($@"{Root}\{name}\Order.cs");
         await MustHaveOnlyLink($"Read {name}/Order.cs, please.", $"{name}/Order.cs", $@"{Root}\{name}\Order.cs");
      }
   }

   [XF] public async Task a_filename_links_as_a_whole_without_its_folder()
   {
      foreach (var name in Filenames)
      {
         _index.AddFile($@"{Root}\{name}");
         await MustHaveOnlyLink($"Read {name}, please.", name, $@"{Root}\{name}");
      }
   }

   [XF] public async Task words_that_the_same_punctuation_separates_still_link_one_by_one_when_no_file_has_that_name()
   {
      _index.AddFile($@"{Root}\Order{{Line}}.cs");
      _index.AddType("Shop.Order", $@"{Root}\Order.cs", line: 3);
      _index.AddType("Shop.Line", $@"{Root}\Line.cs", line: 3);
      var links = await _index.ForDirectory(Root).LocalLinksInAsync("Order{Line} and Order, Line");
      links.Select(it => it.Link.Text).Must().SequenceEqual(["Order", "Line", "Order", "Line"]);
   }

   [XF] public async Task a_shorter_file_in_another_checkout_is_offered_beside_the_longest_local_one()
   {
      _index.AddFile($@"{Root}\Shop,Old");
      _index.AddFile(@"D:\Other\Shop");
      var reference = (await _index.ForDirectory(Root).FindLinksAsync("Shop,Old")).Single();
      reference.ResolveAll().SelectMany(it => it.Destinations).Select(it => it.FilePath)
               .Must().SequenceEqual([$@"{Root}\Shop,Old", @"D:\Other\Shop"]);
   }

   [XF] public async Task an_escaped_space_in_a_file_uri_belongs_to_the_link()
   {
      _index.AddFile($@"{Root}\Shop Docs\Terms.md");
      await MustHaveOnlyLink("Read file:///C:/Shop/Shop%20Docs/Terms.md, please.", "file:///C:/Shop/Shop%20Docs/Terms.md", $@"{Root}\Shop Docs\Terms.md");
   }

   [XF] public async Task a_removed_file_leaves_its_full_path_without_a_link()
   {
      const string path = @"C:\Shop\can't read (a, b) - c\Order.cs";
      _index.AddFile(path);
      _index.RemoveFile(path);
      (await _index.ForAbsolutePaths().LocalLinksInAsync($"Read {path}.")).Must().BeEmpty();
   }

   [XF] public async Task a_file_outside_the_watched_folders_links_too()
   {
      using var temporary = new Worktrees.TemporaryShopWorktrees();
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([]));
      foreach (var name in FolderNames)
      {
         var folder = Directory.CreateDirectory(Path.Combine(temporary.OutsideBoth, name, "Shop Docs")).FullName;
         var path = Path.Combine(folder, "trace.log");
         await File.WriteAllTextAsync(path, "Traced");
         var context = index.ForAbsolutePaths(new Dictionary<string, string> { ["TEMP"] = temporary.OutsideBoth });
         string[] spellings = StartsWithWord(name) ? [path, $@"%TEMP%\{name}\Shop Docs\trace.log"] : [path];
         foreach (var text in spellings.Select(it => $"Read {it}, then stop."))
         {
            await context.LocalLinksInAsync(text);
            await index.CatchUpAsync();
            var link = (await context.LocalLinksInAsync(text)).Single().Link;
            text.Must().Be($"Read {link.Text}, then stop.");
            link.Resolve().Single().FilePath.Must().Be(path);
         }
      }
   }

   async Task MustHaveOnlyLink(string text, string linkText, string filePath)
   {
      var links = await _index.ForDirectory(Root).LocalLinksInAsync(text);
      links.Select(it => it.Link.Text).Must().SequenceEqual([linkText]);
      links.Single().Link.Resolve().Single().FilePath.Must().Be(filePath);
   }

   static bool StartsWithWord(string name) => char.IsLetterOrDigit(name[0]);

   public void Dispose() => _index.Dispose();
}
