using System.Collections.Concurrent;

namespace tracking;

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

            change(tracking);
            tracking.UpdatedAt = DateTime.UtcNow.ToString("o");
            return UpdateResult.Updated;
        }
    }
}
