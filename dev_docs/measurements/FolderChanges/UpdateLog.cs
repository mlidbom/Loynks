using System.Diagnostics;
using System.Threading.Channels;
using Loynks.Indexing;

namespace Loynks;

/// <summary>
/// Run.ps1 compiles this into its copy of Loynks, and adds the calls that measure each update there. Changes that other
/// programs make in the watched folders are left out, so that an update contains only what the trial changed.
/// </summary>
public static class UpdateLog
{
   static readonly Channel<MeasuredUpdate> _updates = Channel.CreateUnbounded<MeasuredUpdate>();
   static readonly SemaphoreSlim _changes = new(0);
   static string _measuredFolder = "";
   static int _losses;

   public static void MeasureOnly(string folder) => _measuredFolder = folder + Path.DirectorySeparatorChar;

   /// <summary>Lost notifications arrive as the watched folder itself.</summary>
   public static bool Includes(string changedPath)
   {
      var isLoss = (changedPath + Path.DirectorySeparatorChar).Equals(_measuredFolder, StringComparison.OrdinalIgnoreCase);
      if (isLoss) Interlocked.Increment(ref _losses);
      return isLoss || changedPath.StartsWith(_measuredFolder, StringComparison.OrdinalIgnoreCase);
   }

   public static (int Files, int CSharpFiles) SizeOf(SourceIndex index)
   {
      var sources = ((FolderIndex)index).Current.Sources;
      return (sources.Paths.Count(), sources.Paths.Count(it => sources.At(it)!.ContentHash != null));
   }

   /// <summary>The index waits for this instead of its interval, so that one update always covers one whole change.</summary>
   public static Task WaitForChangeAsync(CancellationToken stopping) => _changes.WaitAsync(stopping);

   public static async Task<MeasuredUpdate> UpdateAsync()
   {
      _changes.Release();
      using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(1));
      return await _updates.Reader.ReadAsync(limit.Token).ConfigureAwait(false);
   }

   public static int TakeLosses() => Interlocked.Exchange(ref _losses, 0);
   public static void Forget()
   {
      while (_updates.Reader.TryRead(out _)) {}
   }

   public static IDisposable Measure() => new Measurement();

   public sealed record MeasuredUpdate(double CpuMs, double ElapsedMs, long Allocated);

   sealed class Measurement : IDisposable
   {
      readonly long _started = Stopwatch.GetTimestamp();
      readonly TimeSpan _cpu = Environment.CpuUsage.TotalTime;
      readonly long _allocated = GC.GetTotalAllocatedBytes();

      public void Dispose() => _updates.Writer.TryWrite(new MeasuredUpdate(
         (Environment.CpuUsage.TotalTime - _cpu).TotalMilliseconds,
         Math.Round(Stopwatch.GetElapsedTime(_started).TotalMilliseconds, 1),
         GC.GetTotalAllocatedBytes() - _allocated));
   }
}
