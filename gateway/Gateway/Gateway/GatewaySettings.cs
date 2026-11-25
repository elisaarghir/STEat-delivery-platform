namespace gateway;

public class GatewayRoute
{
    public string Prefix { get; set; } = "";
    public string Url { get; set; } = "";
    public string Strip { get; set; } = "";
}

public class GatewaySettings
{
    public string FrontUrl { get; set; } = "";
    public List<GatewayRoute> Routes { get; set; } = [];
}
