namespace Loynks.Specifications;

/// <summary>Verify the existing checkout behaviour through the local portion of the unified result.</summary>
static class LocalMatches
{
   internal static async Task<IReadOnlyList<LinkSpan>> LocalLinksInAsync(this ILinkContext context, string text) =>
      (await context.FindLinksAsync(text)).SelectMany(it => it.LocalLinks).ToArray();
}
