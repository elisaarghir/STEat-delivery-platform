using DeliveryService.Shared;
using System.Globalization;

namespace OrderServer;

public enum UpdateResult
{
    Updated,
    NotFound,
    InvalidTransition
}

public static class OrderStore
{
    private static readonly JsonFile<DeliveryOrder> File = new("deliveries");
    private static Dictionary<Guid, DeliveryOrder> Orders = LoadOrders();
    private static readonly object UpdateLock = new();

    private static Dictionary<Guid, DeliveryOrder> LoadOrders()
    {
        var orders = File.Load().ToDictionary(o => Guid.Parse(o.Id));
        var initial = JsonFile<DeliveryOrder>.LoadInitial("initial/deliveries.json").ToDictionary(o => Guid.Parse(o.Id));
        bool changed = false;

        foreach (var (id, order) in orders)
        {
            // Older files have no cleanup marker. The sample deliveries never created topics.
            if (FinishedAt(order) != null && order.TopicCleanupPending == null && !initial.ContainsKey(id))
            {
                order.TopicCleanupPending = true;
                changed = true;
            }
        }

        foreach (var (id, order) in initial)
        {
            changed |= orders.TryAdd(id, order);
        }

        if (changed) File.Save(orders.Values);
        return orders;
    }

    private static void Persist(Guid id, DeliveryOrder order)
    {
        var updated = new Dictionary<Guid, DeliveryOrder>(Orders) { [id] = order.Copy() };
        File.Save(updated.Values);
        Orders = updated;
    }

    public static void Save(Guid id, DeliveryOrder order)
    {
        lock (UpdateLock)
        {
            Persist(id, order);
        }
    }

    public static DeliveryOrder? GetById(Guid id)
    {
        lock (UpdateLock)
        {
            return Orders.GetValueOrDefault(id)?.Copy();
        }
    }

    public static List<DeliveryOrder> GetAll(string? status)
    {
        lock (UpdateLock)
        {
            return Orders.Values
                .Where(o => status == null || o.Status == status)
                .OrderBy(o => o.CreatedAt)
                .Select(o => o.Copy())
                .ToList();
        }
    }

    public static UpdateResult ChangeStatus(Guid id, string expectedStatus, string newStatus, Action<DeliveryOrder>? change, out DeliveryOrder? order)
    {
        lock (UpdateLock)
        {
            order = Orders.GetValueOrDefault(id)?.Copy();
            if (order == null)
            {
                return UpdateResult.NotFound;
            }

            if (order.Status != expectedStatus)
            {
                return UpdateResult.InvalidTransition;
            }

            order.Status = newStatus;
            change?.Invoke(order);
            Persist(id, order);
            return UpdateResult.Updated;
        }
    }

    public static void MarkTopicForCleanup(Guid id) => Update(id, order => order.TopicCleanupPending = true);

    public static void MarkTopicCleaned(string orderId) =>
        Update(Guid.Parse(orderId), order => order.TopicCleanupPending = false);

    public static List<string> GetTopicsFinishedBefore(DateTime cutoffUtc)
    {
        lock (UpdateLock)
        {
            return Orders.Values
                .Where(order => order.TopicCleanupPending == true
                    && DateTimeOffset.TryParse(FinishedAt(order), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var finishedAt)
                    && finishedAt.UtcDateTime < cutoffUtc)
                .Select(order => order.Id)
                .ToList();
        }
    }

    private static string? FinishedAt(DeliveryOrder order) => order.Status switch
    {
        OrderStatus.Delivered => order.DeliveredAt,
        OrderStatus.Failed => order.FailedAt,
        _ => null
    };

    public static DeliveryOrder Update(Guid id, Action<DeliveryOrder> change)
    {
        lock (UpdateLock)
        {
            DeliveryOrder order = Orders[id].Copy();
            change(order);
            Persist(id, order);
            return order;
        }
    }
}
