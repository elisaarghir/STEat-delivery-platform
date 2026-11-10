using DeliveryService.Shared;
using System.Collections.Concurrent;
using System.Globalization;

namespace TrackingServer;

public enum UpdateResult
{
    Updated,
    NotFound,
    AlreadyCompleted
}

public static class TrackingStore
{
    private static readonly ConcurrentDictionary<Guid, DeliveryTracking> Trackings = new();
    private static readonly ConcurrentDictionary<string, Guid> FollowIdByOrderId = new();
    private static readonly object WriteLock = new();

    public static bool TryAdd(Guid followId, DeliveryTracking tracking)
    {
        lock (WriteLock)
        {
            if (!FollowIdByOrderId.TryAdd(tracking.OrderId, followId))
            {
                return false;
            }

            Trackings[followId] = tracking;
            return true;
        }
    }

    public static DeliveryTracking? GetById(Guid followId)
    {
        return Trackings.TryGetValue(followId, out DeliveryTracking? tracking) ? tracking : null;
    }

    public static UpdateResult Update(Guid followId, Action<DeliveryTracking> change, out DeliveryTracking? tracking)
    {
        lock (WriteLock)
        {
            if (!Trackings.TryGetValue(followId, out tracking))
            {
                return UpdateResult.NotFound;
            }

            if (tracking.Status == TrackingStatus.Completed)
            {
                return UpdateResult.AlreadyCompleted;
            }

            string now = DateTime.UtcNow.ToString("o");
            change(tracking);
            tracking.UpdatedAt = now;
            if (tracking.Status == TrackingStatus.Completed)
            {
                tracking.CompletedAt = now;
            }

            return UpdateResult.Updated;
        }
    }

    public static List<string> RemoveCompletedBefore(DateTime cutoffUtc)
    {
        lock (WriteLock)
        {
            var expired = Trackings
                .Where(entry => entry.Value.CompletedAt != null
                    && DateTime.Parse(entry.Value.CompletedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) < cutoffUtc)
                .ToList();

            foreach (var entry in expired)
            {
                Trackings.TryRemove(entry.Key, out _);
                FollowIdByOrderId.TryRemove(entry.Value.OrderId, out _);
            }

            return expired.Select(entry => entry.Value.FollowId).ToList();
        }
    }
}
