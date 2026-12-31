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

   /// <summary>A handler can reference a whole view of the client.</summary>
   public void Clear() => _handlers.Locked(it => it.Clear());

   public void NotifyAll() => HandlersOf(_ => true)?.Invoke();

   public void NotifySymbolContexts() => HandlersOf(it => it.IncludesSymbols)?.Invoke();

   public Action? ForChanges(IndexedSources before, IndexedSources after, IEnumerable<string>? changedPaths)
   {
      if (before == after) return null;
      var changed = after.ChangesSince(before, changedPaths);
      if (!changed.Paths && !changed.Declarations) return null;
      return HandlersOf(it => changed.Paths || it.IncludesSymbols);
   }

   Action? HandlersOf(Func<LinkContext, bool> isAffected)
   {
      Action? handlers = null;
      foreach (var (context, handler) in _handlers.Locked(it => it.ToArray()))
         if (isAffected(context)) handlers += handler;
      return handlers;
   }
}
