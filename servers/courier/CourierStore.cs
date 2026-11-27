using DeliveryService.Shared;
using System.Collections.Concurrent;

namespace CourierServer;

public enum DeleteResult
{
    Deleted,
    NotFound,
    HasActiveOrders
}

public enum AssignmentResult
{
    Done,
    NotFound,
    Unavailable,
    AlreadyAssigned,
    NotAssigned
}

public static class CourierStore
{
    private static readonly JsonFile<Courier> File = new("couriers");
    private static readonly ConcurrentDictionary<Guid, Courier> Couriers = new(File.Load().ToDictionary(c => Guid.Parse(c.Id)));
    private static readonly object WriteLock = new();

    public static void Add(Guid id, Courier courier)
    {
        lock (WriteLock)
        {
            Couriers[id] = courier.Copy();
            File.Save(Couriers.Values);
        }
    }

    public static Courier? GetById(Guid id)
    {
        lock (WriteLock)
        {
            return Couriers.GetValueOrDefault(id)?.Copy();
        }
    }

    public static List<Courier> GetAll(bool? available)
    {
        lock (WriteLock)
        {
            return Couriers.Values
                .Where(c => available == null || c.Available == available)
                .OrderBy(c => c.CreatedAt)
                .Select(c => c.Copy())
                .ToList();
        }
    }

    public static Courier? Update(Guid id, Action<Courier> change)
    {
        lock (WriteLock)
        {
            Courier? courier = Couriers.GetValueOrDefault(id)?.Copy();
            if (courier == null)
            {
                return null;
            }

            change(courier);
            courier.UpdatedAt = DateTime.UtcNow.ToString("o");
            Couriers[id] = courier.Copy();
            File.Save(Couriers.Values);
            return courier;
        }
    }

    public static AssignmentResult AssignOrder(Guid id, string orderId, out Courier? courier)
    {
        lock (WriteLock)
        {
            courier = Couriers.GetValueOrDefault(id)?.Copy();
            if (courier == null)
            {
                return AssignmentResult.NotFound;
            }

            if (!courier.Available)
            {
                return AssignmentResult.Unavailable;
            }

            if (courier.CurrentOrderIds.Contains(orderId))
            {
                return AssignmentResult.AlreadyAssigned;
            }

            courier.CurrentOrderIds.Add(orderId);
            courier.UpdatedAt = DateTime.UtcNow.ToString("o");
            Couriers[id] = courier.Copy();
            File.Save(Couriers.Values);
            return AssignmentResult.Done;
        }
    }

    public static AssignmentResult ReleaseOrder(Guid id, string orderId, out Courier? courier)
    {
        lock (WriteLock)
        {
            courier = Couriers.GetValueOrDefault(id)?.Copy();
            if (courier == null)
            {
                return AssignmentResult.NotFound;
            }

            if (!courier.CurrentOrderIds.Remove(orderId))
            {
                return AssignmentResult.NotAssigned;
            }

            courier.UpdatedAt = DateTime.UtcNow.ToString("o");
            Couriers[id] = courier.Copy();
            File.Save(Couriers.Values);
            return AssignmentResult.Done;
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
            File.Save(Couriers.Values);
            return DeleteResult.Deleted;
        }
    }
}
