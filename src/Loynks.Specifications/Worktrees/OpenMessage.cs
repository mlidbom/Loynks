using System.Threading.Channels;

namespace Loynks.Specifications.Worktrees;

/// <summary>One message in a view that rescans its text only when <see cref="ILinkContext.Changed"/> fires.</summary>
sealed class OpenMessage(ILinkContext context, string text)
{
   readonly ILinkContext _context = context;
   readonly string _text = text;

   public async Task<ILink[]> LinksAsync() =>
      (await _context.LocalLinksInAsync(_text)).Select(it => it.Link).ToArray();

   public Task<ILink[]> RefreshAfter(Action change, Func<bool> ready) =>
      RefreshAfterAsync(() =>
      {
         change();
         return Task.CompletedTask;
      }, ready);

   public async Task<ILink[]> RefreshAfterAsync(Func<Task> change, Func<bool> ready)
   {
      var refreshes = Channel.CreateBounded<bool>(1);
      _context.Changed += RequestRefresh;
      try
      {
         await change();
         using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
         do
         {
            await refreshes.Reader.ReadAsync(timeout.Token);
         } while (!ready());
         return await LinksAsync();
      }
      finally
      {
         _context.Changed -= RequestRefresh;
      }

      void RequestRefresh() => refreshes.Writer.TryWrite(true);
   }
}
