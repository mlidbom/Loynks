using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing;

/// <summary>
/// Checks only explicitly requested files. A caller reads the last answer and can start a batch,
/// but never waits for a disk operation. Batches publish in order, even across a catch-up.<br/>
/// A folder that doesn't exist takes a single check, regardless of how many files in it are requested.
/// </summary>
sealed class ExternalFiles(LinkSubscriptions subscriptions, CancellationToken stopping)
{
   readonly IThreadShared<Requests> _requests = IThreadShared.New(new Requests());
   readonly LinkSubscriptions _subscriptions = subscriptions;
   readonly CancellationToken _stopping = stopping;

   public Destination? Lookup(string path) =>
      Path.GetDirectoryName(path) is { } folder ? LookupIn(folder, [Path.GetFileName(path)]).SingleOrDefault().File : null;

   /// <summary>The files with any of these names that <paramref name="folder"/> had when it was last checked.</summary>
   public IReadOnlyList<(string Filename, Destination File)> LookupIn(string folder, IReadOnlyCollection<string> filenames) => _requests.Locked(requests =>
   {
      // No watcher follows an external file. A later request gives us a chance to discover
      // its creation or deletion without polling while no view asks about it.
      if (requests.Pending == null)
      {
         var batch = requests.Pending = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
         requests.Last = CheckAfterAsync(requests.Last, batch);
      }
      GetOrAdd(requests.Pending, folder, () => new HashSet<string>(StringComparer.OrdinalIgnoreCase)).UnionWith(filenames);

      var known = GetOrAdd(requests.Known, folder, () => new KnownFiles());
      known.Requested.UnionWith(filenames);
      return known.FoundAmong(filenames);
   });

   public Task CatchUpAsync() => _requests.Locked(requests =>
   {
      if (requests.Known.Count == 0) return Task.CompletedTask;
      // Seal the earlier batch. Requests arriving after this point must wait their own turn.
      requests.Pending = null;
      var everything = requests.Known.ToDictionary(it => it.Key, it => it.Value.Requested.ToHashSet(StringComparer.OrdinalIgnoreCase));
      return requests.Last = CheckAfterAsync(requests.Last, everything);
   });

   Task CheckAfterAsync(Task previous, Dictionary<string, HashSet<string>> batch) => Task.Run(async () =>
   {
      await previous.ConfigureAwait(false);
      _requests.Locked(it =>
      {
         if (ReferenceEquals(it.Pending, batch)) it.Pending = null;
      });
      var changed = false;
      foreach (var (folder, filenames) in batch) changed |= CheckFolder(folder, filenames);

      if (changed) _subscriptions.NotifyAll();
   }, _stopping);

   /// <summary>Whether any of the answers changed.</summary>
   bool CheckFolder(string folder, HashSet<string> filenames)
   {
      _stopping.ThrowIfCancellationRequested();
      if (filenames.Count > 1 && !Directory.Exists(folder)) return _requests.Locked(it => it.Known[folder].RemoveAll());

      var changed = false;
      foreach (var filename in filenames)
      {
         _stopping.ThrowIfCancellationRequested();
         var path = Path.Combine(folder, filename);
         var exists = File.Exists(path);
         changed |= _requests.Locked(it => exists ? it.Known[folder].Add(filename, path) : it.Known[folder].Remove(filename));
      }
      return changed;
   }

   static TValue GetOrAdd<TValue>(Dictionary<string, TValue> values, string key, Func<TValue> create)
   {
      if (!values.TryGetValue(key, out var value)) values.Add(key, value = create());
      return value;
   }

   /// <summary>The requested files in one folder, and those that existed when they were last checked.</summary>
   sealed class KnownFiles
   {
      readonly Dictionary<string, Destination> _found = new(StringComparer.OrdinalIgnoreCase);

      public HashSet<string> Requested { get; } = new(StringComparer.OrdinalIgnoreCase);

      public IReadOnlyList<(string Filename, Destination File)> FoundAmong(IReadOnlyCollection<string> filenames)
      {
         if (_found.Count == 0) return [];
         return filenames.Where(_found.ContainsKey).Select(it => (it, _found[it])).ToArray();
      }

      public bool Add(string filename, string path) =>
         !_found.ContainsKey(filename) && _found.TryAdd(filename, new Destination(new LinkKind.File(), Path.GetFullPath(path), null, null));

      public bool Remove(string filename) => _found.Remove(filename);

      public bool RemoveAll()
      {
         var hadAny = _found.Count > 0;
         _found.Clear();
         return hadAny;
      }
   }

   sealed class Requests
   {
      public Dictionary<string, KnownFiles> Known { get; } = new(StringComparer.OrdinalIgnoreCase);
      /// <summary>The filenames to check in each folder, until their batch starts.</summary>
      public Dictionary<string, HashSet<string>>? Pending { get; set; }
      public Task Last { get; set; } = Task.CompletedTask;
   }
}
