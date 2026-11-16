using CoreWCF.Web;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Text;

namespace OrderServer;

public abstract class JsonServiceClient
{
    private readonly HttpClient _http;
    private readonly string _serviceName;

    protected JsonServiceClient(HttpClient http, string serviceName)
    {
        _http = http;
        _serviceName = serviceName;
    }

    protected Task<TResponse> PostAsync<TResponse>(string path, object? body = null)
    {
        return SendAsync<TResponse>(HttpMethod.Post, path, body);
    }

    protected Task<TResponse> GetAsync<TResponse>(string path)
    {
        return SendAsync<TResponse>(HttpMethod.Get, path, null);
    }

    private async Task<TResponse> SendAsync<TResponse>(HttpMethod method, string path, object? body)
    {
        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(method, path) { Content = body == null ? null : ToJsonContent(body) };
            response = await _http.SendAsync(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new WebFaultException<string>($"{_serviceName} service is unreachable.", HttpStatusCode.BadGateway);
        }

        using (response)
        {
            string text = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new WebFaultException<string>(ReadErrorMessage(text), response.StatusCode);
            }

            return FromJson<TResponse>(text);
        }
    }

    private static HttpContent ToJsonContent(object body)
    {
        using var stream = new MemoryStream();
        new DataContractJsonSerializer(body.GetType()).WriteObject(stream, body);
        var content = new ByteArrayContent(stream.ToArray());
        content.Headers.ContentType = new("application/json");
        return content;
    }

    private static T FromJson<T>(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream)!;
    }

    private string ReadErrorMessage(string body)
    {
        try
        {
            return FromJson<string>(body);
        }
        catch
        {
            return $"{_serviceName} service returned an error.";
        }
    }
}
