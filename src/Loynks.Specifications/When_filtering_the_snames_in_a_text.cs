using Compze.Must;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Loynks.Specifications;

public class When_filtering_the_snames_in_a_text : IDisposable
{
   const string Folder = @"C:\Shop";
   const string Source = @"C:\Shop\Orders.cs";
   const string EverySname = "once orderId _folder it_is_saved utf8 Order OrderLine";
   const string EverySentenceStart = "Yes. Order Yes! Order Yes? Order";

   readonly InMemorySourceIndex _index = new();
   readonly ILinkContext _context;

   public When_filtering_the_snames_in_a_text()
   {
      foreach (var sname in EverySname.Split(' ').Append("Id")) _index.AddMethod("Shop." + sname, Source, line: 1);
      _context = _index.ForDirectory(Folder);
   }

   async Task<string> LinksInAsync(string text) => string.Join(' ', (await _context.FindLinksAsync(text)).Select(it => it.Text));

   public class with_no_rule : When_filtering_the_snames_in_a_text
   {
      [XF] public void no_rule_is_on_by_default() =>
         _index.SnameFilter.Must().Be(new SnameFilterConfig
         {
            RequireCamelCaseForLowercase = false, RequirePascalCaseAtSentenceStart = false, ExcludeSingleWordFiles = false, MinimumWordLength = 1
         });
      [XF] public async Task every_sname_links() => (await LinksInAsync(EverySname)).Must().Be(EverySname);
      [XF] public async Task every_sentence_start_links() => (await LinksInAsync(EverySentenceStart)).Must().Be("Order Order Order");
   }

   public class with_camelCase_required_for_lowercase : When_filtering_the_snames_in_a_text
   {
      public with_camelCase_required_for_lowercase() => _index.SnameFilter = new() { RequireCamelCaseForLowercase = true };

      [XF] public async Task only_the_ordinary_lowercase_word_does_not_link() =>
         (await LinksInAsync(EverySname)).Must().Be("orderId _folder it_is_saved utf8 Order OrderLine");
      [XF] public async Task sentence_starts_link() => (await LinksInAsync(EverySentenceStart)).Must().Be("Order Order Order");
      [XF] public async Task a_qname_links() => (await LinksInAsync("Shop.once")).Must().Be("Shop.once");
      [XF] public async Task a_part_of_an_unmatched_chain_links() => (await LinksInAsync("once.Missing and Missing.once")).Must().Be("once once");
      [XF] public async Task a_word_before_a_period_does_not_link() => (await LinksInAsync("Only once. Then once...")).Must().Be("");
      [XF] public async Task words_joined_by_a_hyphen_or_a_slash_do_not_link() =>
         (await LinksInAsync("at-once once/orderId once/twice")).Must().Be("orderId");
      [XF] public void it_still_resolves() => _context.Resolve("once").Single().FilePath.Must().Be(Source);
      [XF] public async Task it_is_still_found_by_a_search() =>
         (await _context.SearchSymbolsAsync("once", maxHits: 10)).Hits.Single().Reference.Must().Be("Shop.once");

      public class and_a_file_with_the_same_name : with_camelCase_required_for_lowercase
      {
         public and_a_file_with_the_same_name() => _index.AddFile(@"C:\Shop\once");

         [XF] public async Task the_name_links_to_both() =>
            (await _context.FindLinksAsync("once")).Single().Kinds.Must().ContainExactlyInAnyOrder(
               [new LinkKind.File(), new LinkKind.Symbol.Member.Method()]);
      }

      public class and_a_file_in_another_folder_whose_path_contains_the_sname : with_camelCase_required_for_lowercase
      {
         public and_a_file_in_another_folder_whose_path_contains_the_sname() => _index.AddFile(@"C:\Other\at\once");

         [XF] public async Task the_path_links_only_to_the_file() =>
            (await _context.FindLinksAsync("at/once")).Single().ResolveAll().SelectMany(it => it.Destinations)
               .Single().FilePath.Must().Be(@"C:\Other\at\once");
      }
   }

   public class with_PascalCase_required_at_the_start_of_a_sentence : When_filtering_the_snames_in_a_text
   {
      public with_PascalCase_required_at_the_start_of_a_sentence() => _index.SnameFilter = new() { RequirePascalCaseAtSentenceStart = true };

      [XF] public async Task a_single_capitalized_word_does_not_link_there() => (await LinksInAsync(EverySentenceStart)).Must().Be("");
      [XF] public async Task a_word_with_two_capitals_links_there() => (await LinksInAsync("Yes. OrderLine is saved.")).Must().Be("OrderLine");
      [XF] public async Task lowercase_snames_link_there() => (await LinksInAsync("Yes. once orderId. orderId")).Must().Be("once orderId orderId");
      [XF] public async Task a_qname_links_there() => (await LinksInAsync("Yes. Order.Missing or Shop.Order")).Must().Be("Order Shop.Order");
      [XF] public async Task the_same_word_links_inside_a_sentence() => (await LinksInAsync("An Order is saved. The Order too.")).Must().Be("Order Order");

      [XF] public async Task quotes_brackets_and_formatting_do_not_hide_the_start_of_a_sentence() =>
         (await LinksInAsync("Yes. `Order` (yes.) \"Order\" **Yes.** **Order** “Yes.” (Order)")).Must().Be("");
      [XF] public async Task a_number_can_end_a_sentence() => (await LinksInAsync("It has 7. Order is one.")).Must().Be("");

      [XF] public async Task a_word_links_at_the_start_of_the_text() => (await LinksInAsync("Order")).Must().Be("Order");
      [XF] public async Task a_word_links_at_the_start_of_a_line() => (await LinksInAsync("Yes.\nOrder\r\n  Order")).Must().Be("Order Order");
      [XF] public async Task a_word_links_after_a_colon() => (await LinksInAsync("The types: Order")).Must().Be("Order");
      [XF] public async Task a_word_links_at_the_start_of_a_list_item() =>
         (await LinksInAsync("1. Order\n 12. `Order`\n- Order\n- 1.2. Order\n> 3. **Order**")).Must().Be("Order Order Order Order Order");

      public class and_a_file_in_another_folder_whose_name_contains_the_sname : with_PascalCase_required_at_the_start_of_a_sentence
      {
         const string Notes = @"C:\Other\Order-Notes.md";

         public and_a_file_in_another_folder_whose_name_contains_the_sname() => _index.AddFile(Notes);

         [XF] public async Task the_filename_there_leads_only_to_the_file() =>
            (await FilesOfTheOnlyReferenceInAsync("Yes. Order-Notes.md")).Must().SequenceEqual([Notes]);
         [XF] public async Task the_filename_inside_a_sentence_also_leads_to_the_symbol() =>
            (await FilesOfTheOnlyReferenceInAsync("Read Order-Notes.md")).Must().ContainExactlyInAnyOrder([Notes, Source]);

         async Task<IEnumerable<string>> FilesOfTheOnlyReferenceInAsync(string text) =>
            (await _context.FindLinksAsync(text)).Single().ResolveAll().SelectMany(it => it.Destinations).Select(it => it.FilePath);
      }
   }

   public class with_single_word_files_excluded : When_filtering_the_snames_in_a_text
   {
      public with_single_word_files_excluded()
      {
         _index.SnameFilter = new() { ExcludeSingleWordFiles = true };
         foreach (var file in new[] { "branch", "Return", "LICENSE", "規則", "TestUsingWildcards", "pre-push", "_redirects", "utf16", "Terms.md", @"tools\gradlew" })
            _index.AddFile(Path.Combine(Folder, file));
      }

      [XF] public async Task a_single_word_does_not_link_to_a_file() =>
         (await LinksInAsync("branch Return return LICENSE license gradlew")).Must().Be("");
      [XF] public async Task a_word_in_a_script_without_capitals_does_not_link_to_a_file() => (await LinksInAsync("規則")).Must().Be("");
      [XF] public async Task other_filenames_link() =>
         (await LinksInAsync("TestUsingWildcards pre-push _redirects utf16 Terms.md")).Must().Be("TestUsingWildcards pre-push _redirects utf16 Terms.md");
      [XF] public async Task a_file_links_with_its_folder() => (await LinksInAsync("tools/gradlew")).Must().Be("tools/gradlew");
      [XF] public async Task a_file_links_with_a_position() => (await LinksInAsync("LICENSE:7")).Must().Be("LICENSE:7");
      [XF] public async Task a_part_of_an_unmatched_chain_does_not_link_to_a_file() =>
         (await LinksInAsync("branch.Missing at-branch Terms.LICENSE")).Must().Be("");
      [XF] public async Task snames_of_symbols_link() => (await LinksInAsync(EverySname)).Must().Be(EverySname);
      [XF] public void the_file_still_resolves() => _context.Resolve("branch").Single().FilePath.Must().Be(@"C:\Shop\branch");
      [XF] public async Task the_file_is_still_found_by_a_search() =>
         (await _context.SearchFilesAsync("branch", maxHits: 10)).Hits.Must().HaveCount(1);

      public class and_a_symbol_with_the_same_sname_as_a_file : with_single_word_files_excluded
      {
         public and_a_symbol_with_the_same_sname_as_a_file()
         {
            _index.AddFile(@"C:\Shop\Order");
            _index.AddFile(@"C:\Other\Order");
         }

         [XF] public async Task the_word_links_only_to_the_symbol() =>
            (await FindOrderAsync()).Kinds.Must().SequenceEqual([new LinkKind.Symbol.Member.Method()]);
         [XF] public async Task a_click_leads_only_to_the_symbol() =>
            (await FindOrderAsync()).ResolveAll().SelectMany(it => it.Destinations).Single().FilePath.Must().Be(Source);
         [XF] public async Task its_local_link_leads_only_to_the_symbol() =>
            (await FindOrderAsync()).LocalLinks.Single().Link.Resolve().Single().FilePath.Must().Be(Source);

         async Task<IReference> FindOrderAsync() => (await _context.FindLinksAsync("Order")).Single();
      }

      public class and_camelCase_required_for_lowercase : with_single_word_files_excluded
      {
         public and_camelCase_required_for_lowercase()
         {
            _index.SnameFilter = _index.SnameFilter with { RequireCamelCaseForLowercase = true };
            _index.AddFile(@"C:\Shop\once");
         }

         [XF] public async Task a_word_that_is_the_sname_of_both_a_file_and_a_symbol_does_not_link() => (await LinksInAsync("once")).Must().Be("");
      }

      public class and_a_file_in_another_folder_whose_path_contains_the_name : with_single_word_files_excluded
      {
         public and_a_file_in_another_folder_whose_path_contains_the_name() => _index.AddFile(@"C:\Other\at\branch");

         [XF] public async Task the_path_leads_only_to_the_file_with_that_path() =>
            (await _context.FindLinksAsync("at/branch")).Single().ResolveAll().SelectMany(it => it.Destinations)
               .Single().FilePath.Must().Be(@"C:\Other\at\branch");
      }
   }

   public class with_a_minimum_word_length_of_five : When_filtering_the_snames_in_a_text
   {
      public with_a_minimum_word_length_of_five() => _index.SnameFilter = new() { MinimumWordLength = 5 };

      [XF] public async Task shorter_words_do_not_link() => (await LinksInAsync("once Id at-once Id/once")).Must().Be("");
      [XF] public async Task longer_words_and_snames_with_a_digit_or_an_underscore_link() =>
         (await LinksInAsync(EverySname)).Must().Be("orderId _folder it_is_saved utf8 Order OrderLine");
      [XF] public async Task a_qname_links() => (await LinksInAsync("Shop.Id")).Must().Be("Shop.Id");
      [XF] public async Task a_part_of_an_unmatched_chain_links() => (await LinksInAsync("Missing.Id")).Must().Be("Id");
      [XF] public void a_shorter_sname_still_resolves() => _context.Resolve("Id").Single().FilePath.Must().Be(Source);
      [XF] public void a_length_below_one_is_rejected() =>
         Invoking(() => _index.SnameFilter with { MinimumWordLength = 0 }).Must().Throw<ArgumentOutOfRangeException>();

      public class and_files_with_short_names : with_a_minimum_word_length_of_five
      {
         public and_files_with_short_names()
         {
            foreach (var file in new[] { "once", "main", "a.md", @"tools\run" }) _index.AddFile(Path.Combine(Folder, file));
         }

         [XF] public async Task a_shorter_word_does_not_link_to_a_file() => (await LinksInAsync("once main run")).Must().Be("");
         [XF] public async Task filenames_with_an_extension_and_paths_link() => (await LinksInAsync("a.md tools/run")).Must().Be("a.md tools/run");
      }
   }

   public class with_every_rule : When_filtering_the_snames_in_a_text
   {
      public with_every_rule()
      {
         _index.SnameFilter = new()
         {
            RequireCamelCaseForLowercase = true, RequirePascalCaseAtSentenceStart = true, ExcludeSingleWordFiles = true, MinimumWordLength = 4
         };
         foreach (var word in "a t I one two main branch branches commits deleted another".Split(' '))
            _index.AddFile(Path.Combine(@"C:\Other\refs", word));
         _index.AddMethod("Shop.I", Source, line: 1);
         _index.AddMethod("Shop.branch", Source, line: 1);
      }

      [XF] public async Task each_removes_its_own_snames() =>
         (await LinksInAsync("Save once. Order orderId. OrderLine has an Order Id.")).Must().Be("orderId OrderLine Order");

      [XF] public async Task ordinary_prose_has_no_links() =>
         (await LinksInAsync("I haven't deleted a branch. I recommend another one, since the two branches are 7 commits behind main. Shall I?")).Must().Be("");
   }

   public void Dispose()
   {
      _index.Dispose();
      GC.SuppressFinalize(this);
   }
}
