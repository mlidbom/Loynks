using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing;

/// <summary>Collects the handlers for the views whose text may link differently. The caller invokes them outside the lock.</summary>
sealed class LinkSubscriptions
{
   readonly IThreadShared<Dictionary<LinkContext, Action>> _handlers = IThreadShared.New(new Dictionary<LinkContext, Action>());

   public void Add(LinkContext context, Action handler) =>
      _handlers.Locked(it => it[context] = it.GetValueOrDefault(context) + handler);

   public void Remove(LinkContext context, Action handler) =>
      _handlers.Locked(it =>
      {
         if (it.GetValueOrDefault(context) - handler is { } remaining) it[context] = remaining;
         else it.Remove(context);
      });

   public void NotifyAll()
   {
      foreach (var handler in _handlers.Locked(it => it.Values.ToArray())) handler();
   }

   public Action? ForChanges(IndexedSources before, IndexedSources after, IEnumerable<string>? editedPaths)
   {
      if (before == after) return null;
      var changed = after.PathsWithChangedReferences(before, editedPaths);
      if (changed is { Count: 0 }) return null;

      Action? notify = null;
      foreach (var (context, handler) in _handlers.Locked(it => it.ToArray()))
      {
         var scope = after.ScopeOf(context.WorkingDirectory);
         if (changed == null || changed.Any(path => IndexedSources.ContainsPath(scope, path))) notify += handler;
      }
      return notify;
   }
}
