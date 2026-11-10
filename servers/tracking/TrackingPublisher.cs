using Apache.NMS;
using Apache.NMS.ActiveMQ;
using DeliveryService.Shared;
using System.Runtime.Serialization.Json;
using System.Text;
using ISession = Apache.NMS.ISession;

namespace TrackingServer;

public class TrackingPublisher : IDisposable
{
    private readonly ILogger<TrackingPublisher> _logger;
    private readonly IConnectionFactory _factory;
    private readonly object _sessionLock = new();
    private IConnection? _connection;
    private ISession? _session;

    public TrackingPublisher(IConfiguration config, ILogger<TrackingPublisher> logger)
    {
        _logger = logger;
        string brokerUri = config["ActiveMQ:BrokerUri"]
            ?? throw new InvalidOperationException("ActiveMQ:BrokerUri is missing in appsettings.json");
        _factory = new ConnectionFactory(brokerUri);
    }

    public static string TopicName(string followId) => $"tracking.{followId}";

    public void Publish(DeliveryTracking tracking)
    {
        try
        {
            lock (_sessionLock)
            {
                ISession session = GetSession();
                using IMessageProducer producer = session.CreateProducer(session.GetTopic(TopicName(tracking.FollowId)));
                producer.DeliveryMode = MsgDeliveryMode.NonPersistent;
                producer.Send(session.CreateTextMessage(ToJson(tracking)));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not publish tracking {FollowId} to ActiveMQ", tracking.FollowId);
            Reset();
        }
    }

    public bool DeleteTopic(string followId)
    {
        try
        {
            lock (_sessionLock)
            {
                ISession session = GetSession();
                session.DeleteDestination(session.GetTopic(TopicName(followId)));
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete topic {Topic} from ActiveMQ", TopicName(followId));
            Reset();
            return false;
        }
    }

    public void Dispose()
    {
        Reset();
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

    private static string ToJson(DeliveryTracking tracking)
    {
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(DeliveryTracking)).WriteObject(stream, tracking);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
