using System.Diagnostics;

namespace Loynks.Specifications;

/// <summary>
/// Tells whether an object is still in memory, without keeping it there. Allocations by other specifications make no difference.
/// </summary>
sealed class ObservedObject(object observed)
{
   readonly WeakReference _observed = new(observed);

   /// <summary>Whether anything references the object. A forced collection removes it otherwise.</summary>
   public bool IsReferenced
   {
      get
      {
         GC.Collect();
         return _observed.IsAlive;
      }
   }

   /// <summary>Whether the last reference goes away, also when a background task that is just ending has it.</summary>
   public async Task<bool> IsReleasedAsync()
   {
      var elapsed = Stopwatch.StartNew();
      while (IsReferenced)
      {
         if (elapsed.Elapsed > TimeSpan.FromSeconds(10)) return false;
         await Task.Delay(20);
      }
      return true;
   }
}
