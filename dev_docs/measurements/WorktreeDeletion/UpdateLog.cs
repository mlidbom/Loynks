using System.Collections.Concurrent;
using System.Diagnostics;

namespace Loynks;

/// <summary>Run.ps1 compiles this into its copy of Loynks, and adds the calls that time updates and count losses there.</summary>
public static class UpdateLog
{
   static readonly ConcurrentQueue<double> _milliseconds = new();
   static int _losses;

   public static IDisposable Time() => new Timing();
   public static void CountLoss() => Interlocked.Increment(ref _losses);

   public static (double[] Milliseconds, int Losses) TakeAll()
   {
      var taken = new List<double>();
      while (_milliseconds.TryDequeue(out var milliseconds)) taken.Add(milliseconds);
      return ([.. taken], Interlocked.Exchange(ref _losses, 0));
   }

   sealed class Timing : IDisposable
   {
      readonly long _started = Stopwatch.GetTimestamp();
      public void Dispose() => _milliseconds.Enqueue(Math.Round(Stopwatch.GetElapsedTime(_started).TotalMilliseconds, 1));
   }
}
