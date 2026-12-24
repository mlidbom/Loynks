namespace Loynks;

/// <summary>Run.ps1 compiles this into its copies of Loynks, and adds the call that records each read of notifications there.</summary>
public static class ReadLog
{
   static readonly Lock _lock = new();
   static Totals _totals = new(0, 0, 0, 0);

   /// <summary>
   /// <see cref="Losses"/> counts the reads that said that notifications were lost. <see cref="Fullest"/> is the size of
   /// the fullest read in bytes: a smaller buffer than that would have overflowed.
   /// </summary>
   public sealed record Totals(int Reads, int Losses, long Bytes, int Fullest);

   public static void Add(int bytes, bool lost)
   {
      lock (_lock)
         _totals = new(_totals.Reads + 1, _totals.Losses + (lost ? 1 : 0), _totals.Bytes + bytes, Math.Max(_totals.Fullest, bytes));
   }

   public static Totals TakeAll()
   {
      lock (_lock)
      {
         var taken = _totals;
         _totals = new(0, 0, 0, 0);
         return taken;
      }
   }
}
