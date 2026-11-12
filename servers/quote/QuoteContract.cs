using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Runtime.Serialization;

namespace QuoteServer;

[ServiceContract]
public interface IQuoteContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "quotes",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryQuote> CreateQuote(QuoteRequest request);

    [OperationContract]
    [WebGet(UriTemplate = "quotes/{id}",
            ResponseFormat = WebMessageFormat.Json)]
    DeliveryQuote GetQuote(string id);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "quotes/{id}/accept",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryQuote AcceptQuote(string id);
}