using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications.Worktrees;

public class When_a_populated_folder_moves_into_one_worktree(MovingShopFolder move) : IClassFixture<MovingShopFolder>
{
   readonly MovingShopFolder _move = move;

   [XF] public void files_and_declarations_inside_the_folder_and_its_subfolder_link_on_arrival() =>
      _move.OnArrival.Must().SequenceEqual(["Manifests.cs", "Manifest", "Packing.md", "Drafts/Details/Manifests.cs"]);

   [XF] public void renaming_the_folder_replaces_the_relative_path_in_the_view() =>
      _move.AfterRename.Must().SequenceEqual(["Manifests.cs", "Manifest", "Packing.md", "Released/Details/Manifests.cs"]);

   [XF] public void the_saved_relative_path_loses_its_destination() => _move.OldPathAfterRename.Must().BeEmpty();

   [XF] public void the_saved_bare_filename_opens_the_moved_file() =>
      _move.FileAfterRename.Must().Be(new Destination(new LinkKind.File(), _move.ReleasedFile, null, null));

   [XF] public void the_saved_class_link_opens_the_moved_declaration() =>
      _move.ClassAfterRename.Must().Be(new Destination(new LinkKind.Symbol.Type.Class(), _move.ReleasedFile, new FilePosition(1, 14), "Manifest"));

   [XF] public void a_file_written_immediately_inside_a_new_subfolder_also_contributes_its_class() =>
      _move.LaterDeclaration.Declaration.Must().Be("DispatchNote");

   [XF] public void deleting_the_folder_removes_all_its_links() => _move.AfterDeletion.Must().BeEmpty();

   [XF] public void the_original_file_and_class_links_no_longer_resolve() =>
      _move.SavedDestinationsAfterDeletion.Must().BeEmpty();

   [XF] public void none_of_the_references_link_in_the_other_worktree() => _move.LinksInMain.Must().BeEmpty();
}
