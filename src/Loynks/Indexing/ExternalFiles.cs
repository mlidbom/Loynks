using System.Collections.Immutable;
using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing;

/// <summary>
/// Checks only explicitly requested files. A caller reads the last answer and can start a batch,
/// but never waits for a disk operation. Batches publish in order, even across a catch-up.
/// </summary>
sealed class ExternalFiles(LinkSubscriptions subscriptions, CancellationToken stopping)
{
   readonly IThreadShared<Requests> _requests = IThreadShared.New(new Requests());
   readonly LinkSubscriptions _subscriptions = subscriptions;
   readonly CancellationToken _stopping = stopping;

   public Destination? Lookup(string path) => _requests.Locked(requests =>
   {
      if (requests.Known.TryGetValue(path, out var answer)) return answer;
      requests.Known = requests.Known.Add(path, null);
      if (requests.Pending == null)
      {
         var batch = requests.Pending = new List<string>();
         requests.Last = CheckAfterAsync(requests.Last, batch);
      }
      requests.Pending.Add(path);
      return null;
   });

   public Task CatchUpAsync() => _requests.Locked(requests =>
   {
      if (requests.Known.Count == 0) return Task.CompletedTask;
      // Seal the earlier batch. Requests arriving after this point must wait their own turn.
      requests.Pending = null;
      return requests.Last = CheckAfterAsync(requests.Last, requests.Known.Keys);
   });

   Task CheckAfterAsync(Task previous, IEnumerable<string> batch) => Task.Run(async () =>
   {
      await previous.ConfigureAwait(false);
      _requests.Locked(it =>
      {
         if (ReferenceEquals(it.Pending, batch)) it.Pending = null;
      });
      var changed = false;
      foreach (var path in batch)
      {
         _stopping.ThrowIfCancellationRequested();
         var exists = File.Exists(path);
         changed |= _requests.Locked(requests =>
         {
            if (exists == (requests.Known[path] != null)) return false;
            requests.Known = requests.Known.SetItem(path, exists ? new Destination(new LinkKind.File(), path, null, null) : null);
            return true;
         });
      }

      if (changed) _subscriptions.NotifyAll();
   }, _stopping);

   sealed class Requests
   {
      public ImmutableDictionary<string, Destination?> Known { get; set; } =
         ImmutableDictionary.Create<string, Destination?>(StringComparer.OrdinalIgnoreCase);
      public List<string>? Pending { get; set; }
      public Task Last { get; set; } = Task.CompletedTask;
   }
}
