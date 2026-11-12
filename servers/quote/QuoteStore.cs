using DeliveryService.Shared;
using System.Collections.Concurrent;

namespace QuoteServer;

public enum AcceptResult
{
    Accepted,
    NotFound,
    Expired,
    AlreadyAccepted
}

public static class QuoteStore
{
    private sealed class Entry
    {
        public DeliveryQuote Quote { get; init; } = new();
        public DateTime ValidUntil { get; init; }
        public bool Accepted { get; set; }
    }

    private static readonly ConcurrentDictionary<string, Entry> Quotes = new();
    private static readonly object AcceptLock = new();

    public static void Save(DeliveryQuote quote, DateTime validUntil)
    {
        Quotes[quote.Id] = new Entry { Quote = quote, ValidUntil = validUntil };
    }

    public static (DeliveryQuote Quote, DateTime ValidUntil)? Get(string id) =>
        Quotes.TryGetValue(id, out var entry) ? (entry.Quote, entry.ValidUntil) : null;

    public static AcceptResult Accept(string id, out DeliveryQuote? quote)
    {
        lock (AcceptLock)
        {
            quote = null;
            if (!Quotes.TryGetValue(id, out var entry))
                return AcceptResult.NotFound;
            if (entry.ValidUntil < DateTime.UtcNow)
                return AcceptResult.Expired;
            if (entry.Accepted)
                return AcceptResult.AlreadyAccepted;

            entry.Accepted = true;
            quote = entry.Quote;
            return AcceptResult.Accepted;
        }
    }

    public static void RemoveExpiredBefore(DateTime cutoff)
    {
        foreach (var entry in Quotes.Where(e => e.Value.ValidUntil < cutoff))
            Quotes.TryRemove(entry.Key, out _);
    }
}
