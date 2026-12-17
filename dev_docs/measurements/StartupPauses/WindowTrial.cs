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

/// <summary>A real Windows Avalonia dispatcher and controls, on the existing isolated trial desktop.</summary>
sealed class WindowTrial : Application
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
      // Fail before creating any UI if the existing test desktop isn't available.
      var name = new StringBuilder(256);
      if (!GetUserObjectInformationW(GetThreadDesktop(GetCurrentThreadId()), 2, name, 512, out _) ||
          name.ToString() != "DesktopEnvironments.WindowsLookedAt") throw new InvalidOperationException("Wrong desktop");
      return AppBuilder.Configure<WindowTrial>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
   }

   readonly TextBox _input = new();
   readonly ListBox _rows = new();
   readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
   readonly List<(double Gap, double Pause)> _samples = new(4096);
   long _last;
   TimeSpan _paused;

   public override void Initialize() => Styles.Add(new FluentTheme());

   public override void OnFrameworkInitializationCompleted()
   {
      var app = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
      var window = new Window { Width = 900, Height = 680, Title = "Loynks startup measurement" };
      DockPanel.SetDock(_input, Dock.Bottom);
      _rows.ItemsSource = Enumerable.Range(1, 2000).Select(i => $"Line {i}   {Message}").ToArray();
      window.Content = new DockPanel { Children = { _input, _rows } };
      window.Opened += async (_, _) =>
      {
         try
         {
            if (window.TryGetPlatformHandle()?.Handle is null or 0) throw new InvalidOperationException("No native window");
            await MeasureAsync(app.Args!);
            app.Shutdown();
         }
         catch (Exception error)
         {
            Console.Error.WriteLine(error);
            app.Shutdown(1);
         }
      };
      app.MainWindow = window;
      base.OnFrameworkInitializationCompleted();
   }

   const string Message = "Use CodeToOpen in Links/CodeToOpen.cs and Dispose. Check the code in the current worktree. " +
                          "Compare Dispose with the declaration of CodeToOpen. See CodeToOpen.cs:7.";

   async Task MeasureAsync(string[] args)
   {
      var (version, pass, main, others) = (args[0], args[1], args[2], args[3]);
      var config = new SourceIndexConfig([new(main), new(others)]);
      var row = 0;
      _timer.Tick += (_, _) =>
      {
         if (!Dispatcher.UIThread.CheckAccess()) throw new InvalidOperationException("Expected UI thread");
         var now = Stopwatch.GetTimestamp();
         var paused = GC.GetTotalPauseDuration();
         _samples.Add((Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds, (paused - _paused).TotalMilliseconds));
         _last = now;
         _paused = paused;
         _input.Text = "Typing " + row;
         _input.CaretIndex = _input.Text.Length;
         _rows.ScrollIntoView(row++ % 2000);
      };

      Reset();
      _timer.Start();
      await Task.Delay(1000);
      Reset();
      await Task.Delay(1000);
      var idle = Gaps();

      using var process = Process.GetCurrentProcess();
      var startupBytes = GC.GetTotalAllocatedBytes(true);
      var cpu = process.TotalProcessorTime;
      Reset();
      var start = Stopwatch.GetTimestamp();
      using var index = await SourceIndex.WatchAsync(config);
      var context = index.ForDirectory(main);
      var returned = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
      IReadOnlyList<LinkSpan> links;
      do
      {
         links = await context.FindLinksAsync(Message);
         if (links.Any(it => it.Link.Text == "CodeToOpen")) break;
         if (Stopwatch.GetElapsedTime(start).TotalMinutes > 2) throw new TimeoutException();
         await Task.Delay(30);
      } while (true);
      var first = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
      var cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds;
      var allocated = GC.GetTotalAllocatedBytes(true) - startupBytes;
      await Task.Delay(100);
      var startup = Gaps();

      var one = links.First(it => it.Link.Text == "CodeToOpen").Link;
      var many = links.First(it => it.Link.Text == "Dispose").Link;
      var spaced = pass == "spaced";
      var single = await Clicks(one, spaced);
      var ambiguous = await Clicks(many, spaced);
      if (single.Count != 1 || ambiguous.Count < 50) throw new InvalidOperationException("Missing expected symbols");
      await Task.Delay(200);
      var input = new StringBuilder();
      for (var i = 0; i < 30000; i++) input.Append(i).Append(". ").AppendLine(Message);
      var transcript = input.ToString();
      var scans = new List<object>();
      for (var i = 0; i < 3; i++)
      {
         Reset();
         var bytes = GC.GetTotalAllocatedBytes(true);
         var t = Stopwatch.GetTimestamp();
         var pending = context.FindLinksAsync(transcript);
         var callerUs = Stopwatch.GetElapsedTime(t).TotalMicroseconds;
         var found = await pending;
         var total = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
         var scanBytes = GC.GetTotalAllocatedBytes(true) - bytes;
         await Task.Delay(50);
         scans.Add(new { callerUs, total, scanBytes, links = found.Count, ui = Gaps() });
      }
      _timer.Stop();
      var heap = GC.GetTotalMemory(forceFullCollection: true);
      File.WriteAllText(args[4], JsonSerializer.Serialize(new { version, pass, idle, returned, first, cpuMs, allocated, heap, startup,
         single, ambiguous, characters = transcript.Length, scans, issues = index.GetDiagnostics().Count }));
      GC.KeepAlive(index);
   }

   record ClicksTaken(int Count, double BytesPerClick, double[] Microseconds, object? Ui);

   async Task<ClicksTaken> Clicks(ILink link, bool spaced)
   {
      var count = link.Resolve().Count;
      var times = new double[300];
      for (var i = 0; i < 10; i++) link.Resolve();
      if (spaced) Reset();
      long bytes = 0;
      for (var i = 0; i < times.Length; i++)
      {
         if (spaced) await Task.Delay(25);
         var before = GC.GetAllocatedBytesForCurrentThread();
         var start = Stopwatch.GetTimestamp();
         var destinations = link.Resolve();
         times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
         bytes += GC.GetAllocatedBytesForCurrentThread() - before;
         if (destinations.Count != count) throw new InvalidOperationException("Checkout changed during click sample");
      }
      return new ClicksTaken(count, bytes / (double)times.Length, times, spaced ? Gaps() : null);
   }

   void Reset()
   {
      _samples.Clear();
      _last = Stopwatch.GetTimestamp();
      _paused = GC.GetTotalPauseDuration();
   }

   object Gaps()
   {
      var slowest = _samples.MaxBy(it => it.Gap);
      return new { ticks = _samples.Count, peakMs = slowest.Gap, pauseAtPeakMs = slowest.Pause,
         totalPauseMs = _samples.Sum(it => it.Pause), over50 = _samples.Count(it => it.Gap >= 50),
         over100 = _samples.Count(it => it.Gap >= 100) };
   }
}
