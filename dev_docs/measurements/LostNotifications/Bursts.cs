using System.Diagnostics;
using System.Text.Json.Nodes;

// Deletes the same files under all the watchers at once, so that each size of buffer sees the same burst.
const int filesPerFolder = 8;
var directory = Path.GetFullPath(args[0]);
if (!directory.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Use a directory under TEMP.");
var repeats = int.Parse(args[1]);
var folders = int.Parse(args[2]);
var watched = Directory.CreateDirectory(Path.Combine(directory, "watched")).FullName;
using (var git = Process.Start(new ProcessStartInfo("git", ["init", "--quiet", watched]) { CreateNoWindow = true })!) await git.WaitForExitAsync();
File.WriteAllText(Path.Combine(watched, ".gitignore"), "bin/\n");
File.WriteAllText(Path.Combine(watched, "Order.cs"), "class Order {}");

var watchers = args[3..].Select(program => new Watcher(program, watched, directory)).ToArray();
foreach (var watcher in watchers) await watcher.WaitUntilReadyAsync();
for (var repeat = 1; repeat <= repeats; repeat++)
foreach (var busy in new[] { false, true })
foreach (var threads in new[] { 1, 8 })
{
   var outputs = Enumerable.Range(0, folders).AsParallel().Select(CreateOutput).ToArray();
   await Task.Delay(500);
   foreach (var watcher in watchers) await watcher.TakeAsync();

   using var done = new CancellationTokenSource();
   var burners = busy ? Enumerable.Range(0, Environment.ProcessorCount).Select(_ => new Thread(() => Burn(done.Token))).ToArray() : [];
   foreach (var burner in burners) burner.Start();
   var elapsed = Stopwatch.StartNew();
   Parallel.ForEach(outputs, new ParallelOptions { MaxDegreeOfParallelism = threads }, output => Directory.Delete(output, recursive: true));
   var deletionMs = Math.Round(elapsed.Elapsed.TotalMilliseconds);
   done.Cancel();
   foreach (var burner in burners) burner.Join();
   await Task.Delay(500);

   foreach (var watcher in watchers)
   {
      var row = new JsonObject { ["buffer"] = watcher.Buffer, ["repeat"] = repeat, ["busy"] = busy, ["threads"] = threads, ["deletionMs"] = deletionMs };
      foreach (var (name, value) in await watcher.TakeAsync()) row[name] = value!.DeepClone();
      Console.WriteLine(row.ToJsonString());
   }
}
foreach (var watcher in watchers) watcher.Dispose();

string CreateOutput(int number)
{
   var output = Path.Combine(watched, "src", "Surfaces", $"Shop.Purchasing.Area{number % 50}.Specifications.Integration", "bin", "Release",
                             "net11.0-windows10.0.19041.0", $"copied-output-{number}");
   Directory.CreateDirectory(output);
   for (var i = 0; i < filesPerFolder; i++) File.WriteAllText(Path.Combine(output, $"Shop.Purchasing.Copied.Output.{i}.dll"), "output");
   return output;
}

static void Burn(CancellationToken done)
{
   while (!done.IsCancellationRequested) Thread.SpinWait(1000);
}

/// <summary>A process with one size of buffer, whose program is in a folder named for that size.</summary>
sealed class Watcher : IDisposable
{
   readonly Process _process;
   public string Buffer { get; }

   public Watcher(string program, string watched, string directory)
   {
      Buffer = Path.GetFileName(Path.GetDirectoryName(program)!);
      var cache = Directory.CreateDirectory(Path.Combine(directory, "cache", Buffer)).FullName;
      _process = Process.Start(new ProcessStartInfo(program, [watched, cache])
      {
         UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true
      })!;
   }

   public async Task WaitUntilReadyAsync()
   {
      if (await _process.StandardOutput.ReadLineAsync() != "ready") throw new InvalidOperationException($"The index with {Buffer} did not start.");
   }

   public async Task<JsonObject> TakeAsync()
   {
      await _process.StandardInput.WriteLineAsync();
      await _process.StandardInput.FlushAsync();
      return JsonNode.Parse((await _process.StandardOutput.ReadLineAsync())!)!.AsObject();
   }

   public void Dispose()
   {
      _process.StandardInput.Close();
      _process.WaitForExit();
      _process.Dispose();
   }
}
