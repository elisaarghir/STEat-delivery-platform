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
    private static readonly JsonFile<DeliveryTracking> File = new("tracking");
    private static readonly ConcurrentDictionary<Guid, DeliveryTracking> Trackings = new(File.Load().ToDictionary(t => Guid.Parse(t.FollowId)));
    private static readonly Dictionary<string, Guid> FollowIdByOrderId = Trackings.ToDictionary(t => t.Value.OrderId, t => t.Key);
    private static readonly object WriteLock = new();

    public static bool TryAdd(Guid followId, DeliveryTracking tracking)
    {
        lock (WriteLock)
        {
            if (!FollowIdByOrderId.TryAdd(tracking.OrderId, followId))
            {
                return false;
            }

            Trackings[followId] = tracking.Copy();
            File.Save(Trackings.Values);
            return true;
        }
    }

    public static DeliveryTracking? GetById(Guid followId)
    {
        lock (WriteLock)
        {
            return Trackings.GetValueOrDefault(followId)?.Copy();
        }
    }

    public static UpdateResult Update(Guid followId, Action<DeliveryTracking> change, out DeliveryTracking? tracking)
    {
        lock (WriteLock)
        {
            tracking = Trackings.GetValueOrDefault(followId)?.Copy();
            if (tracking == null)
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

            Trackings[followId] = tracking.Copy();
            File.Save(Trackings.Values);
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
                FollowIdByOrderId.Remove(entry.Value.OrderId);
            }

            if (expired.Count > 0) File.Save(Trackings.Values);
            return expired.Select(entry => entry.Value.FollowId).ToList();
        }
    }
}
