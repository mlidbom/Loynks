using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Loynks;

/// <summary>Exercise the published API while an input-priority timer types into a real Avalonia window.</summary>
sealed class EditTrial : Application
{
   [DllImport("user32.dll")]
   static extern nint GetThreadDesktop(uint thread);

   [DllImport("kernel32.dll")]
   static extern uint GetCurrentThreadId();

   [DllImport("user32.dll", CharSet = CharSet.Unicode)]
   static extern bool GetUserObjectInformationW(nint handle, int index, StringBuilder value, int bytes, out int needed);

   [STAThread]
   static int Main(string[] args)
   {
      var desktop = new StringBuilder(256);
      if (!GetUserObjectInformationW(GetThreadDesktop(GetCurrentThreadId()), 2, desktop, 512, out _) ||
          desktop.ToString() != "DesktopEnvironments.WindowsLookedAt") throw new InvalidOperationException("Wrong desktop");
      return AppBuilder.Configure<EditTrial>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
   }

   public override void Initialize() => Styles.Add(new FluentTheme());

   public override void OnFrameworkInitializationCompleted()
   {
      var app = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
      var input = new TextBox();
      var window = new Window { Width = 600, Height = 200, Content = input, Title = "Loynks edit measurements" };
      window.Opened += async (_, _) =>
      {
         var args = app.Args!;
         try
         {
            if (window.TryGetPlatformHandle()?.Handle is null or 0) throw new InvalidOperationException("No native window");
            await MeasureAsync(input, args[0], args[1], args[2]);
            app.Shutdown();
         }
         catch (Exception error)
         {
            File.WriteAllText(args[2] + ".err", error.ToString());
            app.Shutdown(1);
         }
      };
      app.MainWindow = window;
      base.OnFrameworkInitializationCompleted();
   }

   static async Task MeasureAsync(TextBox input, string folder, string mode, string output)
   {
      var ticks = new List<(double Gap, double Pause)>();
      var last = Stopwatch.GetTimestamp();
      var paused = GC.GetTotalPauseDuration();
      var typed = 0;
      var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
      timer.Tick += (_, _) =>
      {
         var now = Stopwatch.GetTimestamp();
         var current = GC.GetTotalPauseDuration();
         ticks.Add((Stopwatch.GetElapsedTime(last, now).TotalMilliseconds, (current - paused).TotalMilliseconds));
         last = now;
         paused = current;
         input.Text = "Typing " + ++typed;
         input.CaretIndex = input.Text.Length;
      };
      timer.Start();
      await Task.Delay(500);

      var root = Path.Combine(folder, "trees");
      var main = Path.Combine(root, "main");
      var incoming = Path.Combine(folder, "incoming");
      var entered = Path.Combine(main, "added");
      var renamed = Path.Combine(main, "moved");
      var item = Path.Combine(main, "Item1.cs");
      var original = await File.ReadAllTextAsync(item);
      var copies = Directory.GetDirectories(root).Length;
      var files = Directory.GetFiles(main, "*.cs").Length;
      var moved = Directory.GetFiles(incoming, "*.cs").Length;
      var config = new SourceIndexConfig([new(root)]);
#if CANDIDATE
      // This trial times the updates themselves. The release it compares with has no interval between them.
      config = config with { UpdateInterval = TimeSpan.Zero };
#endif
      using var index = await SourceIndex.WatchAsync(config);
      await index.CatchUpAsync();
      var context = index.ForDirectory(main);
      var link = (await context.FindLinksAsync("Item1.Save")).Single();
      var local = link.LocalLinks.Single().Link;
      if (link.ResolveAll().Count != copies || local.Resolve().Single().Position?.Line != 1)
         throw new InvalidOperationException("Unexpected original locations");
      // Warm both the save and folder paths before counting allocations. Each pass
      // starts from the same directory layout and the same method position.
      await Task.Run(async () =>
      {
         await SaveTwice();
         var empty = Path.Combine(main, "Warmup");
         var outside = Directory.CreateDirectory(Path.Combine(folder, "outside")).FullName;
         await File.WriteAllTextAsync(Path.Combine(outside, "Warmup.cs"), "namespace Warming; class Ready {}");
         Directory.Move(outside, empty);
         await Until(() => context.Resolve("Warming.Ready").Any());
         Directory.Move(empty, outside);
         await Until(() => !context.Resolve("Warming.Ready").Any());
      });
      var heap = GC.GetTotalMemory(true);
      var results = new List<object>();
      using var process = Process.GetCurrentProcess();
      await Task.Delay(400);

      await Sample("single", async () =>
      {
         for (var i = 0; i < 5; i++) await SaveTwice();
      });
      await Sample("arrival", async () =>
      {
         Directory.Move(incoming, entered);
         await Until(() => At(entered));
      });
      await Sample("rename", async () =>
      {
         Directory.Move(entered, renamed);
         await Until(() => At(renamed));
      });
      await Sample("departure", async () =>
      {
         Directory.Move(renamed, incoming);
         await Until(() => context.Resolve("Incoming1.Save").Count == 0);
      });

      var clicks = new List<object>();
      // Keep early clicks as well as a second series on the same process. The faster
      // updater reaches the first series several seconds earlier in the JIT's lifetime.
      foreach (var series in new[] { "early", "repeated" })
      foreach (var spelling in new[] { "Item1.Save", "Store.Sales", "Save" })
      {
         var reference = (await context.FindLinksAsync(spelling)).Single();
         var expected = spelling == "Save" ? copies * files : copies;
         var calls = new List<double>();
         for (var i = 0; i < 21; i++)
         {
            await Task.Delay(20);
            var start = Stopwatch.GetTimestamp();
            var places = reference.ResolveAll();
            if (i > 0) calls.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if (places.Count != copies || places.Sum(it => it.Destinations.Count) != expected)
               throw new InvalidOperationException("Wrong number of destinations for " + spelling);
         }
         calls.Sort();
         clicks.Add(new { series, spelling, medianMs = (calls[9] + calls[10]) / 2, maxMs = calls[^1] });
      }

      timer.Stop();
      if (index.GetDiagnostics().Count != 0) throw new InvalidOperationException("Indexing issues");
      File.WriteAllText(output, JsonSerializer.Serialize(new { mode, copies, files, moved, heap, results, clicks }));

      async Task SaveTwice()
      {
         await File.WriteAllTextAsync(item, "\n" + original);
         await Until(() => local.Resolve().SingleOrDefault()?.Position?.Line == 2);
         await File.WriteAllTextAsync(item, original);
         await Until(() => local.Resolve().SingleOrDefault()?.Position?.Line == 1);
      }

      bool At(string directory) =>
         context.Resolve("Incoming" + moved + ".Save").SingleOrDefault()?.FilePath ==
         Path.Combine(directory, "Incoming" + moved + ".cs");

      async Task Sample(string phase, Func<Task> act)
      {
         ticks.Clear();
         var gc = GC.GetTotalPauseDuration();
         var cpu = process.TotalProcessorTime;
         var start = Stopwatch.GetTimestamp();
         var allocated = GC.GetTotalAllocatedBytes(true);
         await Task.Run(act);
         var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
         var bytes = GC.GetTotalAllocatedBytes(true) - allocated;
         var cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds;
         var gcMs = (GC.GetTotalPauseDuration() - gc).TotalMilliseconds;
         await Task.Delay(100);
         var peak = ticks.MaxBy(it => it.Gap);
         results.Add(new { phase, elapsedMs, bytes, cpuMs, gcMs, ticks = ticks.Count,
                           peakMs = peak.Gap, gcAtPeakMs = peak.Pause, over50 = ticks.Count(t => t.Gap > 50) });
      }
   }

   static async Task Until(Func<bool> ready)
   {
      var timeout = Stopwatch.StartNew();
      while (!ready())
      {
         if (timeout.Elapsed.TotalSeconds > 45) throw new TimeoutException("Watcher did not publish the expected change");
         await Task.Delay(5);
      }
   }
}
