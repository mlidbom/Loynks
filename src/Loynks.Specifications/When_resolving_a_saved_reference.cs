using Compze.Must;
using Compze.xUnitBDD;

namespace Loynks.Specifications;

public class When_resolving_a_saved_reference
{
   const string Here = @"C:\Shop";
   const string Other = @"D:\Other";
   const string FileHere = @"C:\Shop\Orders.cs";
   const string FileThere = @"D:\Other\Orders.cs";

   [XF] public async Task the_same_qname_in_a_different_worktree_can_move_and_disappear()
   {
      using var supplied = new InMemorySourceIndex();
      supplied.AddMethod("Shop.Order.Save", FileHere, 4);
      supplied.AddMethod("Shop.Order.Save", FileThere, 5);
      var context = supplied.ForDirectory(Here);
      var link = (await context.FindLinksAsync("See Order.Save.")).Single();
      var first = link.ResolveAll();
      first.Single(it => !it.IsLocal).Root.Must().Be(Other);
      supplied.RemoveFile(FileThere);
      link.ResolveAll().Single().IsLocal.Must().BeTrue();
      supplied.AddMethod("Shop.Order.Save", FileThere, 15);
      link.ResolveAll().Single(it => !it.IsLocal).Destinations.Single().Position!.Value.Line.Must().Be(15);
      first.Single(it => !it.IsLocal).Destinations.Single().Position!.Value.Line.Must().Be(5);
   }

   [XF] public async Task a_suffix_in_one_folder_and_a_single_word_in_another_retain_their_own_ranges()
   {
      using var index = new InMemorySourceIndex();
      index.AddMethod("Other.Save", FileHere, 7);
      index.AddMethod("Old.Order.Save", FileThere, 8);
      index.AddMethod("New.Order.Save", @"E:\Next\Sales.cs", 9);
      var reference = (await index.ForDirectory(Here).FindLinksAsync("See New.Order.Save")).Single();
      var matches = reference.ResolveAll();
      matches.Single(it => it.Root == Here).Range.Must().Be(14..18);
      matches.Single(it => it.Root == Other).Range.Must().Be(8..18);
      matches.Single(it => it.Root == @"E:\Next").Range.Must().Be(4..18);
   }

   [XF] public async Task a_file_and_a_symbol_in_distinct_folders_both_contribute_their_kinds()
   {
      using var index = new InMemorySourceIndex();
      index.AddType("Shop.Order", FileHere, 3);
      index.AddFile(@"D:\Other\Order");
      var reference = (await index.ForDirectory(Here).FindLinksAsync("Order")).Single();
      reference.Kinds.Must().ContainExactlyInAnyOrder([new LinkKind.File(), new LinkKind.Symbol.Type.Class()]);
      reference.LocalLinks.Single().Link.Kinds.Single().Must().BeExactType<LinkKind.Symbol.Type.Class>();
      reference.ResolveAll().Single(it => !it.IsLocal).Destinations.Single().Kind.Must().BeExactType<LinkKind.File>();
   }

   [XF] public async Task absolute_paths_keep_their_message_specific_siblings()
   {
      using var index = new InMemorySourceIndex();
      index.AddFile(@"D:\Other\before.png");
      index.AddFile(@"D:\Other\after.png");
      index.AddFile(@"C:\Shop\after.png");
      var view = index.ForAbsolutePaths();
      var reference = (await view.FindLinksAsync(@"D:\Other\before.png then after.png")).Last();
      reference.ResolveAll().Single().Destinations.Single().FilePath.Must().Be(@"D:\Other\after.png");
   }

   [XF] public async Task a_local_name_is_still_available_inside_a_longer_path_with_spaces()
   {
      using var index = new InMemorySourceIndex();
      index.AddType("Shop.Order", FileHere, 3);
      index.AddFile(@"D:\Other\Order Details.md");
      var reference = (await index.ForDirectory(Here).FindLinksAsync("See Order Details.md")).Single();
      reference.Text.Must().Be("Order Details.md");
      reference.LocalLinks.Single().Range.Must().Be(4..9);
      reference.ResolveAll().Single(it => it.IsLocal).Range.Must().Be(4..9);
   }

   [XF] public async Task explicit_dot_segments_never_offer_a_second_target_without_the_position()
   {
      using var index = new InMemorySourceIndex();
      index.AddFile(FileHere);
      index.AddFile(FileThere);
      var reference = (await index.ForDirectory(Here).FindLinksAsync("./Orders.cs:15")).Single();
      reference.ResolveAll().Single().Destinations.Single().Position!.Value.Line.Must().Be(15);
   }

   [XF] public async Task a_renamed_interface_keeps_the_two_local_method_targets_and_the_other_exact_one()
   {
      using var index = new InMemorySourceIndex();
      index.AddMethod("Old.IBasket.Save", FileHere, 10);
      index.AddMethod("Old.Cart.Save", FileHere, 83);
      index.AddMethod("New.ICart.Save", FileThere, 10);
      var context = index.ForDirectory(Here);
      const string message = "See ICart.Save, then ICart.Save.";
      var occurrences = await context.FindLinksAsync(message);
      occurrences.Select(it => it.Range).Must().SequenceEqual([4..14, 21..31]);
      var last = occurrences.Last();
      last.LocalLinks.Single().Range.Must().Be(27..31);
      var all = last.ResolveAll();
      var local = all.Single(it => it.IsLocal);
      local.Range.Must().Be(27..31);
      local.Destinations.Select(it => it.Declaration).Must().ContainExactlyInAnyOrder(["Old.IBasket.Save()", "Old.Cart.Save()"]);
      all.Single(it => !it.IsLocal).Range.Must().Be(21..31);
   }

   [XF] public async Task the_type_part_of_a_finalizer_elsewhere_can_still_link_here()
   {
      using var index = new InMemorySourceIndex();
      index.AddType("Shop.Order", FileHere, 3);
      index.AddSymbol("Shop.Order.~()", FileThere, new LinkKind.Symbol.Member.Finalizer(), new FilePosition(4));
      var link = (await index.ForDirectory(Here).FindLinksAsync("~Order()")).Single();
      link.LocalLinks.Single().Range.Must().Be(1..6);
      link.ResolveAll().Single(it => it.IsLocal).Range.Must().Be(1..6);
   }

   [XF] public async Task an_overlapping_match_does_not_replace_a_complete_local_filename_with_a_crossing_path()
   {
      using var index = new InMemorySourceIndex();
      index.AddFile(@"C:\Shop\Order Details.md");
      index.AddFile(@"D:\Other\Sales Order");
      var links = await index.ForDirectory(Here).FindLinksAsync("Sales Order Details.md");
      links.SelectMany(it => it.LocalLinks).Single().Link.Text.Must().Be("Order Details.md");
   }
}
