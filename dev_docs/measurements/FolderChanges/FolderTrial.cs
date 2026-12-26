using System.Diagnostics;
using System.Text.Json;
using Loynks;

var directory = Path.GetFullPath(args[0]);
if (!directory.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Use a directory under TEMP.");
var commit = args[1];
var source = args[2];
var repetitions = int.Parse(args[3]);
var ignoredFiles = int.Parse(args[4]);
var alsoWatched = File.ReadAllLines(args[5]);

var cache = Directory.CreateDirectory(Path.Combine(directory, "cache")).FullName;
Environment.SetEnvironmentVariable("TEMP", cache);
Environment.SetEnvironmentVariable("TMP", cache);

var trees = Path.Combine(directory, "trees");
var worktrees = new BuiltWorktrees(trees, source, kept: 1, ignoredFiles);
if (!Directory.Exists(worktrees.Deleted)) await worktrees.CreateAsync();
await worktrees.DeleteAsync();

UpdateLog.MeasureOnly(trees);
IEnumerable<string> watched = [trees, .. alsoWatched];
using var index = await SourceIndex.WatchAsync(new SourceIndexConfig(watched.Select(it => new WatchFolderConfig(it))));
try { await index.CatchUpAsync(); }
catch (IOException) when (index.GetDiagnostics().Count > 0) { } // Some watched folder can't be read. Everything else is indexed.

var context = index.ForDirectory(worktrees.Main);
context.Changed += () => { };
var sharedFile = (await context.FindLinksAsync(await worktrees.SharedFileAsync())).Single();
var trialFolder = Path.Combine(worktrees.Main, "FolderTrial");
var renamedFolder = trialFolder + "Renamed";
var ignoredFolder = Path.Combine(Path.GetDirectoryName(Directory.GetFiles(worktrees.Main, "*.csproj", SearchOption.AllDirectories)[0])!, "obj");
var saved = Path.Combine(worktrees.Main, "SavedByFolderTrial.cs");
var (files, csharpFiles) = UpdateLog.SizeOf(index);
var sharedByOthers = sharedFile.ResolveAll().Count; // Another watched folder can contain checkouts of the source.

UpdateLog.Forget();
var warmingUp = true;
for (var repetition = 0; repetition <= repetitions; repetition++)
{
   var type = $"SavedIn{repetition}";
   await MeasureAsync("file saved", () => File.WriteAllText(saved, $"class {type};"), () => Links(type));
   await MeasureAsync("folder added", AddFolder, () => Links("FolderTrial/Type0.cs"));
   await MeasureAsync("folder renamed", () => Directory.Move(trialFolder, renamedFolder), () => Links("FolderTrialRenamed/Type0.cs"));
   await MeasureAsync("folder removed", () => Directory.Delete(renamedFolder, recursive: true), async () => !await Links("FolderTrialRenamed/Type0.cs"));
   await MeasureAsync("ignored folder added, file saved", BuildAndSave, () => Links(type + "Built"));
   Directory.Delete(ignoredFolder, recursive: true);
   if (warmingUp)
   {
      warmingUp = false;
      continue;
   }
   await MeasureAsync("worktree added", () => worktrees.CreateAsync().GetAwaiter().GetResult(), () => Task.FromResult(sharedFile.ResolveAll().Count == sharedByOthers + 1));
   await MeasureAsync("worktree removed", () => worktrees.DeleteAsync().GetAwaiter().GetResult(), () => Task.FromResult(sharedFile.ResolveAll().Count == sharedByOthers));

   void BuildAndSave()
   {
      Directory.CreateDirectory(ignoredFolder);
      File.WriteAllText(saved, $"class {type}Built;");
   }
}
File.Delete(saved);

void AddFolder()
{
   Directory.CreateDirectory(trialFolder);
   for (var i = 0; i < 3; i++) File.WriteAllText(Path.Combine(trialFolder, $"Type{i}.cs"), $"namespace Trial; class Type{i} {{ void Save() {{}} }}");
   for (var i = 0; i < 2; i++) File.WriteAllText(Path.Combine(trialFolder, $"Notes{i}.md"), "notes");
}

async Task<bool> Links(string text) => (await context.FindLinksAsync(text)).Any(it => it.ResolveAll().Count > 0);

async Task MeasureAsync(string change, Action make, Func<Task<bool>> hasArrived)
{
   GC.Collect();
   make();
   await Task.Delay(300); // For the last notifications to arrive.
   var update = await UpdateLog.UpdateAsync();
   if (!await hasArrived()) throw new InvalidOperationException($"The update didn't show: {change}");
   var losses = UpdateLog.TakeLosses();
   if (warmingUp) return;
   Console.WriteLine(JsonSerializer.Serialize(new
   {
      commit, files, csharpFiles, ignoredFiles, change, update.CpuMs, update.ElapsedMs, update.Allocated, losses, heap = GC.GetTotalMemory(false)
   }));
}
