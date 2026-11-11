using DeliveryService.Shared;
using System.Collections.Concurrent;

namespace OrderServer;

public enum UpdateResult
{
    Updated,
    NotFound,
    InvalidTransition
}

public static class OrderStore
{
    private static readonly ConcurrentDictionary<Guid, DeliveryOrder> Orders = new();
    private static readonly object UpdateLock = new();

    public static void Save(Guid id, DeliveryOrder order)
    {
        Orders[id] = order;
    }

    public static DeliveryOrder? GetById(Guid id)
    {
        return Orders.TryGetValue(id, out DeliveryOrder? order) ? order : null;
    }

    public static List<DeliveryOrder> GetAll(string? status)
    {
        return Orders.Values
            .Where(o => status == null || o.Status == status)
            .OrderBy(o => o.CreatedAt)
            .ToList();
    }

    public static UpdateResult ChangeStatus(Guid id, string expectedStatus, string newStatus, string? followId, out DeliveryOrder? order)
    {
        lock (UpdateLock)
        {
            if (!Orders.TryGetValue(id, out order))
            {
                return UpdateResult.NotFound;
            }

            if (order.Status != expectedStatus)
            {
                return UpdateResult.InvalidTransition;
            }

            order.Status = newStatus;
            if (followId != null)
            {
                order.FollowId = followId;
            }

            return UpdateResult.Updated;
        }
    }
}
