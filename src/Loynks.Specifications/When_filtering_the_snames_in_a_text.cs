using Compze.Must;
using Compze.xUnitBDD;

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
         _index.SnameFilter.Must().Be(new SnameFilterConfig { RequireCamelCaseForLowercase = false, RequirePascalCaseAtSentenceStart = false });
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

   public class with_both_rules : When_filtering_the_snames_in_a_text
   {
      public with_both_rules() =>
         _index.SnameFilter = new() { RequireCamelCaseForLowercase = true, RequirePascalCaseAtSentenceStart = true };

      [XF] public async Task each_removes_its_own_snames() =>
         (await LinksInAsync("Save once. Order orderId. OrderLine has an Order.")).Must().Be("orderId OrderLine Order");
   }

   public void Dispose()
   {
      _index.Dispose();
      GC.SuppressFinalize(this);
   }
}
