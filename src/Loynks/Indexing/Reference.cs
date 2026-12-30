namespace Loynks.Indexing;

/// <summary>An occurrence keeps its original message, ranges and context, never the index snapshot it was drawn from.</summary>
sealed class Reference(LinkContext context, string message, LinkSpan occurrence, IReadOnlyList<LinkSpan> localLinks) : IReference
{
   readonly LinkContext _context = context;
   readonly string _message = message;

   public Range Range { get; } = occurrence.Range;
   public ILink Link { get; } = occurrence.Link;
   public string Text => Link.Text;
   public IReadOnlyList<LinkKind> Kinds => Link.Kinds;
   public IReadOnlyList<LinkSpan> LocalLinks { get; } = localLinks;

   public IReadOnlyList<ReferenceMatch> ResolveAll() => _context.CurrentResolution(_message).Resolve(this);

   /// <summary>Merge two ordered scans. Keep every local link exactly once, in its original coordinates.</summary>
   public static IReadOnlyList<IReference> Combine(LinkContext context, string message, IReadOnlyList<LinkSpan> all,
                                                    IReadOnlyList<LinkSpan> local, CancellationToken cancellationToken)
   {
      var references = new List<IReference>(all.Count);
      var next = 0;
      foreach (var span in all)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var start = span.Range.Start.Value;
         var end = span.Range.End.Value;
         while (next < local.Count && local[next].Range.Start.Value < start) AddLocal();
         if (references.Count > 0 && references[^1].Range.End.Value > start) continue;

         var first = next;
         while (next < local.Count && local[next].Range.End.Value <= end)
         {
            cancellationToken.ThrowIfCancellationRequested();
            next++;
         }

         // Paths with gaps can cross rather than nest. Never cut a local path in two.
         if (next < local.Count && local[next].Range.Start.Value < end)
         {
            next = first;
            continue;
         }

         IReadOnlyList<LinkSpan> inside = (next - first) switch
         {
            0 => [],
            1 => [local[first]],
            _ => local.Skip(first).Take(next - first).ToArray()
         };
         references.Add(new Reference(context, message, span, inside));
      }
      while (next < local.Count) AddLocal();
      return references;

      void AddLocal()
      {
         var span = local[next++];
         references.Add(new Reference(context, message, span, [span]));
      }
   }
}
