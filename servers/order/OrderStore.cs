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

    public static UpdateResult ChangeStatus(Guid id, string expectedStatus, string newStatus, Action<DeliveryOrder>? change, out DeliveryOrder? order)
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
            change?.Invoke(order);
            return UpdateResult.Updated;
        }
    }

    public static void Update(Guid id, Action<DeliveryOrder> change)
    {
        lock (UpdateLock)
        {
            if (Orders.TryGetValue(id, out DeliveryOrder? order))
            {
                change(order);
            }
        }
    }
}
