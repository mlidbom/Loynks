using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;
using static Compze.Must.MustActions;

namespace Loynks.Specifications.Worktrees;

public class When_indexing_cannot_finish
{
   [XF] public async Task an_unsupported_repository_is_reported_without_hiding_healthy_checkouts()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateMainAsync();
      Directory.CreateDirectory(shop.Linked);
      await Git.Run(shop.Linked, "init", "--quiet");
      var config = Path.Combine(shop.Linked, ".git", "config");
      var original = await File.ReadAllTextAsync(config);
      await Git.Run(shop.Linked, "config", "core.repositoryformatversion", "1");
      await Git.Run(shop.Linked, "config", "extensions.unknownToLoynks", "true");
      await File.WriteAllTextAsync(Path.Combine(shop.Linked, "Unseen.cs"), "class Unseen {}");

      using var index = await SourceIndex.WatchAsync(shop.Config);
      var error = await Record.ExceptionAsync(() => index.CatchUpAsync());
      error.Must().BeExactType<IOException>();
      index.GetDiagnostics().Single().Path.Must().Be(shop.Linked);
      index.ForDirectory(shop.Main).Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(7, 16));
      index.ForDirectory(shop.Linked).Resolve("Unseen").Must().BeEmpty();

      await File.WriteAllTextAsync(config, original);
      await index.CatchUpAsync();
      index.GetDiagnostics().Must().BeEmpty();
      index.ForDirectory(shop.Linked).Resolve("Unseen").Single().Declaration.Must().Be("Unseen");
   }

   [XF] public async Task even_one_missing_configured_root_fails_startup()
   {
      using var shop = new TemporaryShopWorktrees();
      Directory.CreateDirectory(shop.Main);
      var error = await Record.ExceptionAsync(async () =>
      {
         using var index = await SourceIndex.WatchAsync(shop.Config);
      });
      error.Must().BeExactType<DirectoryNotFoundException>();
   }

   [XF] public async Task a_watched_folder_that_goes_missing_is_reported_until_it_returns()
   {
      using var shop = new TemporaryShopWorktrees();
      Directory.CreateDirectory(shop.Main);
      Directory.CreateDirectory(shop.Linked);
      await shop.KeepOutEnclosingCheckoutAsync();
      using var index = await SourceIndex.WatchAsync(shop.Config with { UpdateInterval = TimeSpan.FromHours(1) });
      await index.CatchUpAsync();

      Directory.Delete(shop.Linked);
      (await Record.ExceptionAsync(() => index.CatchUpAsync())).Must().BeExactType<IOException>();
      index.GetDiagnostics().Single().Path.Must().Be(shop.Linked);

      Directory.CreateDirectory(shop.Linked);
      await index.CatchUpAsync();
      index.GetDiagnostics().Must().BeEmpty();
   }

   [SupportedOSPlatform("windows")]
   [XF] public async Task a_folder_that_denies_access_is_reported_until_it_allows_it()
   {
      using var shop = new TemporaryShopWorktrees();
      var folder = Directory.CreateDirectory(Path.Combine(shop.Main, "Invoices"));
      await shop.KeepOutEnclosingCheckoutAsync();
      await File.WriteAllTextAsync(Path.Combine(folder.FullName, "Invoice.cs"), "class Invoice {}");
      var access = folder.GetAccessControl();
      var everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
      var denial = new FileSystemAccessRule(everyone, FileSystemRights.ListDirectory, AccessControlType.Deny);
      access.AddAccessRule(denial);
      folder.SetAccessControl(access);
      using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(shop.Main)]) { UpdateInterval = TimeSpan.FromHours(1) });
      try
      {
         // The privilege SeBackupPrivilege overrides the denial. An administrator's ssh session has it enabled.
         Assert.SkipWhen(CanList(folder), $"This process can list {folder.FullName}, although the folder denies access.");
         (await Record.ExceptionAsync(() => index.CatchUpAsync())).Must().BeExactType<IOException>();
         index.GetDiagnostics().Single().Path.Must().Be(folder.FullName);
      }
      finally
      {
         access.RemoveAccessRule(denial);
         folder.SetAccessControl(access);
      }

      await index.CatchUpAsync();
      index.GetDiagnostics().Must().BeEmpty();
      index.ForDirectory(shop.Main).Resolve("Invoice").Count.Must().Be(1);

      static bool CanList(DirectoryInfo folder)
      {
         try
         {
            _ = folder.GetFileSystemInfos();
            return true;
         }
         catch (UnauthorizedAccessException)
         {
            return false;
         }
      }
   }

   public class while_one_source_is_locked : IAsyncLifetime
   {
      string _file = null!;
      Exception? _failure;
      IReadOnlyList<IndexingIssue> _issues = null!;
      IReadOnlyList<Destination> _unaffected = null!;
      IReadOnlyList<IndexingIssue> _afterRecovery = null!;
      Destination _original = null!;
      Destination _recovered = null!;

      public async ValueTask InitializeAsync()
      {
         using var shop = new TemporaryShopWorktrees();
         await shop.CreateAsync();
         using var index = await SourceIndex.WatchAsync(shop.Config);
         await index.CatchUpAsync();
         var context = index.ForDirectory(shop.Main);
         var link = (await context.LocalLinksInAsync("Order.Save")).Single().Link;
         _original = link.Resolve().Single();
         _file = _original.FilePath;

         using (File.Open(_file, FileMode.Open, FileAccess.Read, FileShare.None))
         {
            _failure = await Record.ExceptionAsync(() => index.CatchUpAsync());
            _issues = index.GetDiagnostics();
            _unaffected = context.Resolve("Basket");
         }

         await index.CatchUpAsync();
         _afterRecovery = index.GetDiagnostics();
         _recovered = link.Resolve().Single();
      }

      [XF] public void the_explicit_wait_fails() => _failure.Must().BeExactType<IOException>();
      [XF] public void the_diagnostic_identifies_the_file() => _issues.Single().Path.Must().Be(_file);
      [XF] public void the_diagnostic_explains_the_failure() => string.IsNullOrWhiteSpace(_issues.Single().Reason).Must().BeFalse();
      [XF] public void another_file_in_the_same_directory_remains_searchable() =>
         Path.GetFileName(_unaffected.Single().FilePath).Must().Be("Basket.cs");

      [XF] public void restoring_access_clears_the_issue() => _afterRecovery.Must().BeEmpty();
      [XF] public void the_original_link_recovers_without_rescanning_its_text() => _recovered.Must().Be(_original);

      public ValueTask DisposeAsync() => ValueTask.CompletedTask;
   }

   [XF] public async Task cancelling_one_wait_leaves_the_other_to_see_the_edit()
   {
      using var shop = new TemporaryShopWorktrees();
      await shop.CreateAsync();
      using var index = await SourceIndex.WatchAsync(shop.Config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(shop.Linked);
      await shop.MoveMethodInLinkedWorktree();

      using var cancellation = new CancellationTokenSource();
      var first = index.CatchUpAsync(cancellation.Token);
      var second = index.CatchUpAsync();
      cancellation.Cancel();
      await InvokingAsync(() => first).Must().ThrowAsync<OperationCanceledException>();
      await second;
      context.Resolve("Order.Save").Single().Position.Must().Be(new FilePosition(47, 16));
   }
}
