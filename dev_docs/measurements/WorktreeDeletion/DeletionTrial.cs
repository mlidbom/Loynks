using System.Diagnostics;
using System.Text.Json;
using Loynks;

var directory = Path.GetFullPath(args[0]);
if (!directory.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Use a directory under TEMP.");
var commit = args[1];
var source = args[2];
var kept = int.Parse(args[3]);
var ignoredFiles = int.Parse(args[4]);
var window = TimeSpan.FromSeconds(int.Parse(args[5]));

var cache = Directory.CreateDirectory(Path.Combine(directory, "cache")).FullName;
Environment.SetEnvironmentVariable("TEMP", cache);
Environment.SetEnvironmentVariable("TMP", cache);

var worktrees = new BuiltWorktrees(Path.Combine(directory, "trees"), source, kept, ignoredFiles);
await worktrees.CreateAsync();
using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(worktrees.Main), new(worktrees.Linked)]));
await index.CatchUpAsync();
var context = index.ForDirectory(worktrees.Main);
var link = (await context.FindLinksAsync(await worktrees.SharedFileAsync())).Single();
if (link.ResolveAll().Count != kept + 2) throw new InvalidOperationException("The link must open in every worktree at first.");
await Task.Delay(TimeSpan.FromSeconds(3));

var refreshes = 0;
context.Changed += () => Interlocked.Increment(ref refreshes);
UpdateLog.TakeAll();
GC.Collect();
using var process = Process.GetCurrentProcess();
var heapBefore = GC.GetTotalMemory(false);
var peakHeap = heapBefore;
var allocatedBefore = GC.GetTotalAllocatedBytes();
var cpuBefore = process.TotalProcessorTime;
double? linksGoneMs = null;
double? deletionCpuMs = null;
double? deletionMs = null;
var elapsed = Stopwatch.StartNew();
var deletion = worktrees.DeleteAsync();
while (elapsed.Elapsed < window || !deletion.IsCompleted)
{
   await Task.Delay(250);
   peakHeap = Math.Max(peakHeap, GC.GetTotalMemory(false));
   if (deletionMs == null && deletion.IsCompleted) (deletionMs, deletionCpuMs) = (elapsed.Elapsed.TotalMilliseconds, CpuMs());
   if (linksGoneMs == null && link.ResolveAll().Count == kept + 1) linksGoneMs = elapsed.Elapsed.TotalMilliseconds;
}
await deletion;

var windowMs = elapsed.Elapsed.TotalMilliseconds;
var cpuMs = CpuMs();
var allocated = GC.GetTotalAllocatedBytes() - allocatedBefore;
var (updates, losses, fullestRead) = UpdateLog.TakeAll();
if (linksGoneMs == null) throw new InvalidOperationException("The link still opens in the deleted worktree.");
if (index.GetDiagnostics().Count != 0) throw new InvalidOperationException("The index reports issues.");
Console.WriteLine(JsonSerializer.Serialize(new
{
   commit, kept, ignoredFiles, windowMs, deletionMs, deletionCpuMs, cpuMs, linksGoneMs, refreshes,
   losses, fullestRead, updates = updates.Length, updatesMs = updates.Sum(), allocated, heapBefore, peakHeap, eachUpdateMs = updates
}));

double CpuMs()
{
   process.Refresh();
   return (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
}
