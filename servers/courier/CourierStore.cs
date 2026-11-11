using DeliveryService.Shared;
using System.Collections.Concurrent;

namespace CourierServer;

public enum DeleteResult
{
    Deleted,
    NotFound,
    HasActiveOrders
}

public static class CourierStore
{
    private static readonly ConcurrentDictionary<Guid, Courier> Couriers = new();
    private static readonly object WriteLock = new();

    public static void Add(Guid id, Courier courier)
    {
        Couriers[id] = courier;
    }

    public static Courier? GetById(Guid id)
    {
        return Couriers.TryGetValue(id, out Courier? courier) ? courier : null;
    }

    public static List<Courier> GetAll(bool? available)
    {
        return Couriers.Values
            .Where(c => available == null || c.Available == available)
            .OrderBy(c => c.CreatedAt)
            .ToList();
    }

    public static Courier? Update(Guid id, Action<Courier> change)
    {
        lock (WriteLock)
        {
            if (!Couriers.TryGetValue(id, out Courier? courier))
            {
                return null;
            }

            change(courier);
            courier.UpdatedAt = DateTime.UtcNow.ToString("o");
            return courier;
        }
    }

    public static DeleteResult Delete(Guid id)
    {
        lock (WriteLock)
        {
            if (!Couriers.TryGetValue(id, out Courier? courier))
            {
                return DeleteResult.NotFound;
            }

            if (courier.CurrentOrderIds.Count > 0)
            {
                return DeleteResult.HasActiveOrders;
            }

            Couriers.TryRemove(id, out _);
            return DeleteResult.Deleted;
        }
    }
}
