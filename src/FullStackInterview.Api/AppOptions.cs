namespace FullStackInterview.Api;

public sealed class AppOptions
{
    /// <summary>Origin used in emailed links. Configured, never taken from the request's Host header.</summary>
    public string PublicUrl { get; set; } = "";
}
