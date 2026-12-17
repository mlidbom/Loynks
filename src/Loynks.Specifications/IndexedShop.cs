using System.Runtime.CompilerServices;
using Loynks.Specifications;
using NCrunch.Framework;
using Xunit;

[assembly: AssemblyFixture(typeof(IndexedShop))]

namespace Loynks.Specifications;

/// <summary>One scan of the committed Shop solution, shared by its read-only specifications.</summary>
public sealed class IndexedShop : IAsyncLifetime
{
   internal static readonly string Folder = Path.Combine(SpecificationsFolder(), "FixtureSolutions", "Shop");
   SourceIndex? _index;

   internal ILinkContext Context { get; private set; } = null!;

   public async ValueTask InitializeAsync()
   {
      _index = await SourceIndex.WatchAsync(new SourceIndexConfig([new WatchFolderConfig(Folder)]));
      await _index.CatchUpAsync();
      Context = _index.ForDirectory(Folder);
   }

   public ValueTask DisposeAsync()
   {
      _index?.Dispose();
      return ValueTask.CompletedTask;
   }

   internal static string File(string relativePath) => Path.GetFullPath(relativePath, Folder);

   // NCrunch builds each csproj in isolation. We want the solution and its real Git checkout.
   static string SpecificationsFolder([CallerFilePath] string sourceFile = "") =>
      Path.GetDirectoryName(NCrunchEnvironment.NCrunchIsResident() ? NCrunchEnvironment.GetOriginalProjectPath() : sourceFile)!;
}
