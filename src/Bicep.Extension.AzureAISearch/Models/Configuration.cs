using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

/// <summary>
/// Extension configuration. Every resource lives inside a single search service, so the service
/// and its credential are supplied once per extension declaration rather than on every resource.
/// </summary>
public class Configuration
{
    [TypeProperty("The name of the search service. The endpoint is derived as 'https://<serviceName>.<endpointSuffix>'. Specify either this or 'endpoint'.")]
    public string? ServiceName { get; set; }

    [TypeProperty("The search service endpoint suffix. Defaults to 'search.windows.net'.")]
    public string? EndpointSuffix { get; set; }

    [TypeProperty("Search token audience URL. Defaults to the public, US Government or China audience for the configured service hostname.")]
    public string? Audience { get; set; }

    [TypeProperty("The full search service endpoint, e.g. 'https://my-search.search.windows.net'. Specify either this or 'serviceName'.")]
    public string? Endpoint { get; set; }

    [TypeProperty("A search service admin API key. Prefer Microsoft Entra authentication where the service allows it.", isSecure: true)]
    public string? ApiKey { get; set; }

    [TypeProperty("A Microsoft Entra access token for 'https://search.azure.com'.", isSecure: true)]
    public string? AccessToken { get; set; }

    [TypeProperty("Whether to authenticate with DefaultAzureCredential (environment, workload identity, managed identity, Azure CLI, ...). Defaults to true when no other credential is supplied.")]
    public bool? UseDefaultAzureCredential { get; set; }
}
