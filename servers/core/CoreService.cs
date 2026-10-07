using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Web;
using DeliveryServer;
using System.Text;
using System.Xml;

namespace proxy;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class DeliveryService : IDeliveryService
{
    public DeliveryReply AskForDelivery(DeliveryRequest request)
    {
        Console.WriteLine($"Delivery asked: {request.RestaurantAddress} -> {request.UserAddress}, price {request.CurrentPrice}");

        return new DeliveryReply
        {
            Status = "accepted",
            Message = $"Delivery from {request.RestaurantAddress} to {request.UserAddress} accepted."
        };
    }
}