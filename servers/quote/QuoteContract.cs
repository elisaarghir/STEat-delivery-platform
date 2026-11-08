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
}