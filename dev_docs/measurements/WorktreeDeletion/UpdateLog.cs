using System.Collections.Concurrent;
using System.Diagnostics;

namespace Loynks;

/// <summary>Run.ps1 compiles this into its copy of Loynks, and adds the calls that time updates and record reads of notifications there.</summary>
public static class UpdateLog
{
   static readonly ConcurrentQueue<double> _milliseconds = new();
   static readonly ConcurrentQueue<(int Bytes, bool Lost)> _reads = new();

   public static IDisposable Time() => new Timing();
   public static void AddRead(int bytes, bool lost) => _reads.Enqueue((bytes, lost));

   /// <summary>The fullest read is in bytes. A smaller buffer than that would have overflowed.</summary>
   public static (double[] Milliseconds, int Losses, int FullestRead) TakeAll()
   {
      var reads = Take(_reads);
      return (Take(_milliseconds), reads.Count(it => it.Lost), reads.Select(it => it.Bytes).DefaultIfEmpty().Max());

      static T[] Take<T>(ConcurrentQueue<T> queue)
      {
         var taken = new List<T>();
         while (queue.TryDequeue(out var next)) taken.Add(next);
         return [.. taken];
      }
   }

   sealed class Timing : IDisposable
   {
      readonly long _started = Stopwatch.GetTimestamp();
      public void Dispose() => _milliseconds.Enqueue(Math.Round(Stopwatch.GetElapsedTime(_started).TotalMilliseconds, 1));
   }
}
