using System.Diagnostics;
using System.Text.Json;
using Loynks;

var directory = Path.GetFullPath(args[0]);
if (!directory.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException();
var library = args[1];
var mode = args[2];
if (mode == "writer")
{
   var output = Directory.CreateDirectory(Path.Combine(directory, "bin", "Debug", "net11.0", "generated", "copy")).FullName;
   var file = Path.Combine(output, "previously-generated-build-output-used-for-a-write-notification-burst.txt");
   File.WriteAllText(file, "generated");
   var timestamp = DateTime.UtcNow;
   for (var wave = 0; wave < 8; wave++)
   {
      for (var i = 0; i < 5000; i++) File.SetLastWriteTimeUtc(file, timestamp.AddSeconds(i));
      Thread.Sleep(200);
   }
   return;
}

var run = Directory.CreateDirectory(Path.Combine(directory, Guid.NewGuid().ToString("N"))).FullName;
Environment.SetEnvironmentVariable("TEMP", run);
Environment.SetEnvironmentVariable("TMP", run);
var trees = Enumerable.Range(1, 2).Select(i => Path.Combine(run, "tree-" + i)).ToArray();
await Task.WhenAll(trees.Select(Prepare));
using var index = await SourceIndex.WatchAsync(new SourceIndexConfig(trees.Select(it => new WatchFolderConfig(it))));
await index.CatchUpAsync();
var context = index.ForDirectory(trees[0]);
var saved = (await context.FindLinksAsync("Order.Save")).Single().Link;
var unchanged = index.ForDirectory(trees[1]);
var source = Path.Combine(trees[0], "Order.cs");
var replacement = Path.Combine(run, "replacement");
var original = File.ReadAllText(source);
using var cpu = Process.GetCurrentProcess();
var refreshes = 0;
context.Changed += () => Interlocked.Increment(ref refreshes);
var latencies = new List<double>();
var before = ProcessIo.Read(cpu);
var start = cpu.TotalProcessorTime;
var elapsed = Stopwatch.StartNew();
var builds = Task.WhenAll(trees.Take(mode == "single" ? 1 : 2).Select(Build));
var expected = 1;
do
{
   await Task.Delay(150);
   File.WriteAllText(replacement, new string('\n', expected++) + original);
   File.Move(replacement, source, true);
   var edit = Stopwatch.StartNew();
   while (saved.Resolve().SingleOrDefault()?.Position?.Line != expected)
   {
      if (edit.Elapsed.TotalSeconds > 45) throw new TimeoutException("Edit was lost.");
      await Task.Delay(5);
   }
   latencies.Add(edit.Elapsed.TotalMilliseconds);
} while (!builds.IsCompleted);
await builds;
var activeMs = elapsed.Elapsed.TotalMilliseconds;
await Task.Delay(5000);
var cpuMs = (cpu.TotalProcessorTime - start).TotalMilliseconds;
var after = ProcessIo.Read(cpu);
if (unchanged.Resolve("Order.Save").Single().Position?.Line != 1 || context.Resolve("input-0000.txt").Count != 0 ||
    index.GetDiagnostics().Count != 0) throw new InvalidOperationException("Wrong answer after build");
var catchUp = Stopwatch.StartNew();
await index.CatchUpAsync();
if (saved.Resolve().Single().Position?.Line != expected) throw new InvalidOperationException("Stale after catch-up");
var catchUpMs = catchUp.Elapsed.TotalMilliseconds;
Console.WriteLine(JsonSerializer.Serialize(new
{
   library, mode, activeMs, cpuMs, reads = after.ReadOperations - before.ReadOperations,
   bytes = after.BytesRead - before.BytesRead, refreshes, latencies, catchUpMs
}));

async Task Prepare(string root)
{
   Directory.CreateDirectory(root);
   await Run(root, "git", "init", "--quiet");
   File.WriteAllText(Path.Combine(root, ".gitignore"), "bin/\nobj/\nassets/\n");
   File.WriteAllText(Path.Combine(root, "Order.cs"), "public class Order { public void Save() {} }");
   File.WriteAllText(Path.Combine(root, "Shop.csproj"), """
      <Project Sdk="Microsoft.NET.Sdk">
         <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
         <ItemGroup><None Update="assets/*.txt" CopyToOutputDirectory="Always" /></ItemGroup>
      </Project>
      """);
   var assets = Directory.CreateDirectory(Path.Combine(root, "assets"));
   for (var i = 0; i < 1000; i++)
   {
      File.WriteAllText(Path.Combine(root, $"Source{i}.cs"), $"namespace Shop; class Product{i} {{ public int Id => {i}; }}");
      if (mode != "replay") File.WriteAllText(Path.Combine(assets.FullName, $"input-{i:0000}.txt"), "data");
   }
}

Task Build(string root) => mode == "replay"
   ? Run(root, Environment.ProcessPath!, root, library, "writer")
   : Run(root, "dotnet", "build", "-maxCpuCount:8", "-lowPriority", "Shop.csproj", "-v:q", "--nologo");

static async Task Run(string root, string program, params string[] arguments)
{
   var start = new ProcessStartInfo(program) { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
      RedirectStandardOutput = true, RedirectStandardError = true };
   foreach (var arg in arguments) start.ArgumentList.Add(arg);
   using var child = Process.Start(start)!;
   var output = child.StandardOutput.ReadToEndAsync();
   var errors = child.StandardError.ReadToEndAsync();
   await child.WaitForExitAsync();
   if (child.ExitCode != 0) throw new InvalidOperationException(await output + await errors);
}
