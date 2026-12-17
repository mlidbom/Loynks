using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Loynks;

/// <summary>Measures only calls to Loynks, with generated messages and no UI or transcript I/O.</summary>
static class Transcript
{
   public static async Task MeasureAsync(ILinkContext context, string root, string scratch)
   {
      const string message = "After the latest changes please read study/Order.cs:2 and check Sample.Order.Save. " +
                             "The file study/New File å.cs is still untracked. " +
                             "Dispose may have several destinations. Compare NestedAdded with SavedVersion0.\n";
      var text = new StringBuilder();
      for (var i = 0; i < 24000; i++) text.Append(i).Append(". ").Append(message);
      var transcript = text.ToString();

      var links = await context.FindLinksAsync(message);
      var single = links.Single(it => it.Link.Text == "Sample.Order.Save").Link;
      var ambiguous = links.Single(it => it.Link.Text == "Dispose").Link;
      if (ambiguous.Resolve().Count < 2 || !links.Any(it => it.Link.Text == "study/New File å.cs"))
         throw new InvalidOperationException("The workload lost a link.");
      for (var i = 0; i < 10; i++) await context.FindLinksAsync(message);
      for (var sample = 1; sample <= 5; sample++)
      {
         for (var i = 0; i < 5; i++) await Scan(message, sample * 5 + i - 4);
         await Scan(transcript, sample);
      }

      for (var sample = 1; sample <= 10; sample++)
      {
         using var cancellation = new CancellationTokenSource();
         var scan = context.FindLinksAsync(transcript, cancellation.Token);
         await Task.Delay(10);
         var start = Stopwatch.GetTimestamp();
         cancellation.Cancel();
         try
         {
            await scan;
            throw new InvalidOperationException("Scan completed before cancellation.");
         }
         catch (OperationCanceledException error) when (error.CancellationToken == cancellation.Token)
         {
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Report(new { mode = "cancel", sample, elapsed });
         }
      }

      var file = Path.Combine(root, "study", "Order.cs");
      var temporary = Path.Combine(scratch, "replacement");
      var original = File.ReadAllText(file);
      try
      {
         for (var sample = 1; sample <= 10; sample++)
         {
            var firstChangedLine = 3 + (sample - 1) * 20;
            var writes = Task.Run(() =>
            {
               for (var i = 0; i < 20; i++)
               {
                  File.WriteAllText(temporary, new string('\n', firstChangedLine - 2 + i) + original);
                  File.Move(temporary, file, overwrite: true);
               }
            });

            var simple = new List<double>();
            var many = new List<double>();
            var timeout = Stopwatch.StartNew();
            do
            {
               for (var i = 0; i < 10; i++)
               {
                  Click(single, simple);
                  Click(ambiguous, many);
               }
               await Task.Delay(1);
               if (timeout.Elapsed.TotalSeconds > 10) throw new TimeoutException();
            } while (single.Resolve().Single().Position?.Line != firstChangedLine + 19);
            await writes;
            Report(new { mode = "click", sample, destinations = ambiguous.Resolve().Count, simple, many });
         }
      }
      finally
      {
         File.WriteAllText(file, original);
      }

      async Task Scan(string input, int sample)
      {
         var before = GC.GetTotalAllocatedBytes(precise: true);
         var start = Stopwatch.GetTimestamp();
         var operation = context.FindLinksAsync(input);
         var returned = Stopwatch.GetTimestamp();
         var found = await operation;
         var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
         var bytes = GC.GetTotalAllocatedBytes(precise: true) - before;
         Report(new { mode = "scan", sample, length = input.Length, links = found.Count,
                      callerUs = Stopwatch.GetElapsedTime(start, returned).TotalMicroseconds, elapsed, bytes });
      }
   }

   static void Click(ILink link, List<double> samples)
   {
      var before = GC.GetTotalPauseDuration();
      var start = Stopwatch.GetTimestamp();
      var destinations = link.Resolve();
      var elapsed = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
      var pause = (GC.GetTotalPauseDuration() - before).TotalMicroseconds;
      samples.Add(elapsed);
      if (elapsed >= 1000) Report(new { mode = "slowClick", elapsed, pause, count = destinations.Count });
      if (destinations.Count == 0) throw new InvalidOperationException("Lost a destination while saving.");
   }

   static void Report<T>(T row) => Console.WriteLine(JsonSerializer.Serialize(row));
}
