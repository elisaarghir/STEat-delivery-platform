namespace gateway;

public class GatewaySettings
{
    public string CooUrl { get; set; } = "";
    public string Ps7Url { get; set; } = "";
    public string FrontUrl { get; set; } = "";
    public string CooPrefix { get; set; } = "/api/";
    public string Ps7Prefix { get; set; } = "/ps7/";
    public bool StripCooPrefix { get; set; } = false;
    public bool StripPs7Prefix { get; set; } = true;
}