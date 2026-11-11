using Apache.NMS;
using Apache.NMS.ActiveMQ;
using DeliveryService.Shared;
using System.Runtime.Serialization.Json;
using System.Text;
using ISession = Apache.NMS.ISession;

namespace OrderServer;

public class OrderPublisher : IDisposable
{
    public const string JobsTopic = "delivery.jobs";

    private readonly ILogger<OrderPublisher> _logger;
    private readonly IConnectionFactory _factory;
    private readonly object _sessionLock = new();
    private IConnection? _connection;
    private ISession? _session;

    public OrderPublisher(IConfiguration config, ILogger<OrderPublisher> logger)
    {
        _logger = logger;
        string brokerUri = config["ActiveMQ:BrokerUri"]
            ?? throw new InvalidOperationException("ActiveMQ:BrokerUri is missing in appsettings.json");
        _factory = new ConnectionFactory(brokerUri);
    }

    public static string OrderTopic(string orderId) => $"order.{orderId}";

    public void PublishNewJob(DeliveryOrder order)
    {
        Publish(JobsTopic, new OrderEvent { Type = OrderEventType.NewJob, Order = order });
    }

    public void PublishJobAccepted(DeliveryOrder order)
    {
        Publish(OrderTopic(order.Id), new OrderEvent { Type = OrderEventType.JobAccepted, Order = order });
        Publish(JobsTopic, new OrderEvent { Type = OrderEventType.JobTaken, Order = order });
    }

    public void PublishDelivered(DeliveryOrder order)
    {
        Publish(OrderTopic(order.Id), new OrderEvent { Type = OrderEventType.Delivered, Order = order });
    }

    public void Dispose()
    {
        Reset();
    }

    private void Publish(string topic, OrderEvent orderEvent)
    {
        try
        {
            lock (_sessionLock)
            {
                ISession session = GetSession();
                using IMessageProducer producer = session.CreateProducer(session.GetTopic(topic));
                producer.DeliveryMode = MsgDeliveryMode.NonPersistent;
                producer.Send(session.CreateTextMessage(ToJson(orderEvent)));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not publish {Type} for order {Id} on {Topic}", orderEvent.Type, orderEvent.Order.Id, topic);
            Reset();
        }
    }

    private ISession GetSession()
    {
        if (_session != null)
        {
            return _session;
        }

        _connection = _factory.CreateConnection();
        _connection.Start();
        _session = _connection.CreateSession(AcknowledgementMode.AutoAcknowledge);
        _logger.LogInformation("Connected to ActiveMQ");
        return _session;
    }

    private void Reset()
    {
        lock (_sessionLock)
        {
            _session?.Dispose();
            _connection?.Dispose();
            _session = null;
            _connection = null;
        }
    }

    private static string ToJson(OrderEvent orderEvent)
    {
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(OrderEvent)).WriteObject(stream, orderEvent);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
