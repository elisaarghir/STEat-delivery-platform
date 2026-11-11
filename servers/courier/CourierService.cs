using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Net;

namespace CourierServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class CourierService : ICourierContract
{
    private readonly ILogger<CourierService> _logger;

    public CourierService(ILogger<CourierService> logger)
    {
        _logger = logger;
    }

    public Courier CreateCourier(CourierDetails details)
    {
        ValidateDetails(details);

        Guid id = Guid.NewGuid();
        string now = DateTime.UtcNow.ToString("o");
        var courier = new Courier
        {
            Id = id.ToString(),
            Name = details.Name.Trim(),
            Phone = details.Phone.Trim(),
            Available = false,
            CreatedAt = now,
            UpdatedAt = now
        };

        CourierStore.Add(id, courier);
        _logger.LogInformation("Courier {Id} created: {Name}", courier.Id, courier.Name);
        return courier;
    }

    public Courier GetCourier(string id)
    {
        Guid guid = ParseId(id);
        return CourierStore.GetById(guid)
            ?? throw Fail(HttpStatusCode.NotFound, $"Courier '{id}' not found.");
    }

    public List<Courier> GetCouriers(string? available)
    {
        if (string.IsNullOrWhiteSpace(available))
        {
            return CourierStore.GetAll(null);
        }

        if (!bool.TryParse(available, out bool filter))
        {
            throw Fail(HttpStatusCode.BadRequest, "available must be true or false.");
        }

        return CourierStore.GetAll(filter);
    }

    public Courier UpdateCourier(string id, CourierDetails details)
    {
        Guid guid = ParseId(id);
        ValidateDetails(details);

        Courier courier = CourierStore.Update(guid, c =>
        {
            c.Name = details.Name.Trim();
            c.Phone = details.Phone.Trim();
        }) ?? throw Fail(HttpStatusCode.NotFound, $"Courier '{id}' not found.");

        _logger.LogInformation("Courier {Id} updated", courier.Id);
        return courier;
    }

    public void DeleteCourier(string id)
    {
        Guid guid = ParseId(id);
        DeleteResult result = CourierStore.Delete(guid);

        if (result == DeleteResult.NotFound)
        {
            throw Fail(HttpStatusCode.NotFound, $"Courier '{id}' not found.");
        }

        if (result == DeleteResult.HasActiveOrders)
        {
            throw Fail(HttpStatusCode.Conflict, $"Courier '{id}' is delivering orders and cannot be deleted.");
        }

        _logger.LogInformation("Courier {Id} deleted", id);
    }

    public Courier SetAvailability(string id, AvailabilityRequest request)
    {
        Guid guid = ParseId(id);
        if (request?.Available is not bool available)
        {
            throw Fail(HttpStatusCode.BadRequest, "available is required and must be true or false.");
        }

        Courier courier = CourierStore.Update(guid, c => c.Available = available)
            ?? throw Fail(HttpStatusCode.NotFound, $"Courier '{id}' not found.");

        _logger.LogInformation("Courier {Id} is now {Availability}", courier.Id, courier.Available ? "available" : "unavailable");
        return courier;
    }

    private void ValidateDetails(CourierDetails details)
    {
        if (details == null
            || string.IsNullOrWhiteSpace(details.Name)
            || string.IsNullOrWhiteSpace(details.Phone))
        {
            throw Fail(HttpStatusCode.BadRequest, "name and phone are required.");
        }
    }

    private Guid ParseId(string id)
    {
        if (!Guid.TryParse(id, out Guid guid))
        {
            throw Fail(HttpStatusCode.BadRequest, $"'{id}' is not a valid courier id.");
        }

        return guid;
    }

    private WebFaultException<string> Fail(HttpStatusCode code, string message)
    {
        _logger.LogWarning("{Code} {Message}", (int)code, message);
        return new WebFaultException<string>(message, code);
    }
}
