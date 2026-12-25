using Compze.Must;

namespace Loynks.Specifications.Searching;

static class HitsThatLink
{
   /// <summary>Writes each <see cref="SearchHit.Reference"/> as a text, and checks that all of it links to the places of the hit.</summary>
   internal static async Task MustLinkIn(this IReadOnlyList<SearchHit> hits, ILinkContext context)
   {
      foreach (var hit in hits)
      {
         var link = (await context.FindLinksAsync(hit.Reference)).Single();
         link.Text.Must().Be(hit.Reference);
         // A path from the working directory leaves out the copies in other checkouts.
         var expected = hit.Places.Where(it => it.IsLocal || !hit.Reference.StartsWith("./", StringComparison.Ordinal));
         var whole = link.ResolveAll().Where(it => it.Range.Equals(link.Range)).ToArray();
         whole.Select(it => it.Root).Must().ContainExactlyInAnyOrder(expected.Select(it => it.Root));
         whole.SelectMany(it => it.Destinations).Where(it => it.Kind == hit.Kind)
              .Must().ContainExactlyInAnyOrder(expected.SelectMany(it => it.Destinations));
      }
   }
}
