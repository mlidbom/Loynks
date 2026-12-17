namespace Shop.Pricing
{
   public sealed record class Unavailable(ProductCode Product);

   union Quote(Price, Unavailable);

   delegate Quote QuoteFor(ProductCode product);

   namespace Campaigns
   {
#if DEBUG
      public sealed record Offer(Price Price);
#elif PREVIEW
      public readonly record struct Offer(Price Price);
#else
      public sealed class Offer;
#endif
   }
}
