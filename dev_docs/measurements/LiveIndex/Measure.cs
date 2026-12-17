using System.Diagnostics;
using System.Text.Json;
using Loynks;

var directory = Path.GetFullPath(args[0]);
var mode = args[1];
var count = int.Parse(args[2]);
var pass = int.Parse(args[3]);
var roots = Enumerable.Range(0, count).Select(i => Path.Combine(directory, "data", $"w{i}")).ToArray();
if (!directory.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase) ||
    !roots.All(root => File.Exists(Path.Combine(root, "study", "Order.cs"))))
   throw new InvalidOperationException("Run Prepare.ps1 in a fresh temporary directory.");

const string method = "Sample.Order.Save";
if (mode is "empty" or "restart")
{
   // Each pair shares a private temporary directory across two fresh processes.
   var temp = Directory.CreateDirectory(Path.Combine(directory, Guid.ParseExact(args[4], "N").ToString("N")));
   Environment.SetEnvironmentVariable("TMP", temp.FullName);
   Environment.SetEnvironmentVariable("TEMP", temp.FullName);
   if (Path.TrimEndingDirectorySeparator(Path.GetTempPath()) != temp.FullName) throw new InvalidOperationException();
   if (temp.EnumerateFiles("*", SearchOption.AllDirectories).Any() != (mode == "restart"))
      throw new InvalidOperationException("Unexpected initial cache state.");
}
var config = new SourceIndexConfig(roots.Select(root => new WatchFolderConfig(root)));
using var process = Process.GetCurrentProcess();
var cpu = process.TotalProcessorTime;
var elapsed = Stopwatch.StartNew();
using var index = await SourceIndex.WatchAsync(config);
var ready = elapsed.Elapsed.TotalMilliseconds;
var context = index.ForDirectory(roots[0]);
var caughtUp = index.CatchUpAsync();
while (context.Resolve(method).Count == 0 && !caughtUp.IsCompleted) await Task.Delay(1);
var first = elapsed.Elapsed.TotalMilliseconds;
await caughtUp;
var complete = elapsed.Elapsed.TotalMilliseconds;
var cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds;
var managed = GC.GetTotalMemory(true);
process.Refresh();
var working = process.WorkingSet64;

for (var i = 0; i < roots.Length; i++)
{
   var view = index.ForDirectory(roots[i]);
   if (view.Resolve(method).Single().Position?.Line != 2 || view.Resolve("NestedAdded").Count != 1 ||
       view.Resolve("NestedIgnored").Count != 0 || view.Resolve($"SavedVersion{i}").Count != 1)
      throw new InvalidOperationException($"Unexpected answers in w{i}");
}

if (mode == "startup")
   Report(new { mode, pass, count, ready, first, complete, cpuMs, managed, working });
else if (mode is "empty" or "restart")
{
   if (index.GetDiagnostics().Count != 0) throw new InvalidOperationException("Incomplete scan");
   var cache = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Loynks")).EnumerateFiles("*.bin").Single();
   Report(new { mode, pass, count, ready, first, complete, cpuMs, managed, working, disk = cache.Length });
}
else if (mode == "transcript")
   await Transcript.MeasureAsync(context, roots[0], directory);
else if (mode == "edits")
{
   var link = (await context.FindLinksAsync(method)).Single().Link;
   var other = (await index.ForDirectory(roots[1]).FindLinksAsync(method)).Single().Link;
   var file = Path.Combine(roots[0], "study", "Order.cs");
   var original = File.ReadAllText(file);
   var temporary = Path.Combine(directory, "replacement");
   try
   {
      var line = 2;
      foreach (var saves in new[] { 1, 20 })
      for (var sample = 1; sample <= 30; sample++)
      {
         var start = Stopwatch.GetTimestamp();
         for (var i = 0; i < saves; i++)
         {
            line++;
            File.WriteAllText(temporary, new string('\n', line - 2) + original);
            File.Move(temporary, file, overwrite: true);
         }
         var last = Stopwatch.GetTimestamp();
         while (link.Resolve().Single().Position?.Line != line)
         {
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > 10) throw new TimeoutException();
            await Task.Delay(1);
         }
         var end = Stopwatch.GetTimestamp();
         if (other.Resolve().Single().Position?.Line != 2) throw new InvalidOperationException("Worktrees disagree");
         Report(new { mode, saves, sample, total = Stopwatch.GetElapsedTime(start, end).TotalMilliseconds,
                      afterSave = Stopwatch.GetElapsedTime(last, end).TotalMilliseconds });
      }
   }
   finally
   {
      File.WriteAllText(file, original);
   }
   await index.CatchUpAsync();
   await Task.Delay(1000);
   for (var sample = 1; sample <= 3; sample++)
   {
      var before = ProcessIo.Read(process);
      var start = process.TotalProcessorTime;
      await Task.Delay(5000);
      var used = process.TotalProcessorTime - start;
      var after = ProcessIo.Read(process);
      Report(new { mode = "idle", sample, seconds = 5, cpuMs = used.TotalMilliseconds,
                   reads = after.ReadOperations - before.ReadOperations, writes = after.WriteOperations - before.WriteOperations,
                   bytesRead = after.BytesRead - before.BytesRead, bytesWritten = after.BytesWritten - before.BytesWritten });
   }
}

static void Report<T>(T row) => Console.WriteLine(JsonSerializer.Serialize(row));
