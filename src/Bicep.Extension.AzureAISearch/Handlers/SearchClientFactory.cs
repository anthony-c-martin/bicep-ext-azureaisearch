using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;

namespace Bicep.Extension.AzureAISearch.Handlers;

/// <summary>
/// Builds data plane clients for the search service described by the extension
/// <see cref="Configuration"/>, using whichever credential was supplied.
/// </summary>
public sealed class SearchClientFactory
{
    private const string DefaultEndpointSuffix = "search.windows.net";

    // Constructing a DefaultAzureCredential re-runs the whole discovery chain, so share one.
    private readonly Lazy<TokenCredential> defaultCredential = new(() => new DefaultAzureCredential());
    private readonly HttpPipelineTransport? transport;

    public SearchClientFactory()
    {
    }

    internal SearchClientFactory(HttpPipelineTransport transport)
    {
        this.transport = transport;
    }

    public SearchIndexClient CreateIndexClient(Configuration configuration)
    {
        var endpoint = Validate(configuration);

        return configuration.ApiKey is { } apiKey
            ? new SearchIndexClient(endpoint, new AzureKeyCredential(apiKey), Options(configuration, endpoint))
            : new SearchIndexClient(endpoint, TokenCredential(configuration), Options(configuration, endpoint));
    }

    public SearchIndexerClient CreateIndexerClient(Configuration configuration)
    {
        var endpoint = Validate(configuration);

        return configuration.ApiKey is { } apiKey
            ? new SearchIndexerClient(endpoint, new AzureKeyCredential(apiKey), Options(configuration, endpoint))
            : new SearchIndexerClient(endpoint, TokenCredential(configuration), Options(configuration, endpoint));
    }

    /// <summary>
    /// Checks that the configuration identifies exactly one service and at most one credential,
    /// returning the service endpoint.
    /// </summary>
    public static Uri Validate(Configuration configuration)
    {
        if (configuration.Audience is not null &&
            (!Uri.TryCreate(configuration.Audience, UriKind.Absolute, out var audience) || audience.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("The Search audience must be an absolute HTTPS URL.");
        }

        var credentials = new[]
        {
            configuration.ApiKey is not null,
            configuration.AccessToken is not null,
        }.Count(supplied => supplied);

        if (credentials > 1)
        {
            throw new InvalidOperationException(
                "Only one of 'apiKey' or 'accessToken' may be set on the Azure AI Search extension configuration.");
        }

        if (credentials == 1 && configuration.UseDefaultAzureCredential == true)
        {
            throw new InvalidOperationException(
                "'useDefaultAzureCredential' cannot be combined with 'apiKey' or 'accessToken'.");
        }

        if (credentials == 0 && configuration.UseDefaultAzureCredential == false)
        {
            throw new InvalidOperationException(
                "No credential was supplied. Set 'apiKey' or 'accessToken', or leave 'useDefaultAzureCredential' unset.");
        }

        return (configuration.Endpoint, configuration.ServiceName) switch
        {
            (not null, not null) => throw new InvalidOperationException(
                "Only one of 'endpoint' or 'serviceName' may be set on the Azure AI Search extension configuration."),
            (not null, null) => Uri.TryCreate(configuration.Endpoint, UriKind.Absolute, out var endpoint)
                ? endpoint
                : throw new InvalidOperationException($"'{configuration.Endpoint}' is not a valid absolute search service endpoint URI."),
            (null, not null) when !string.IsNullOrWhiteSpace(configuration.ServiceName)
                => new Uri($"https://{configuration.ServiceName}.{(configuration.EndpointSuffix ?? DefaultEndpointSuffix).Trim('.')}"),
            _ => throw new InvalidOperationException(
                "Either 'serviceName' or 'endpoint' is required on the Azure AI Search extension configuration."),
        };
    }

    internal SearchClientOptions Options(Configuration configuration, Uri endpoint)
    {
        var options = new SearchClientOptions
        {
            Audience = configuration.Audience is { } audience ? new SearchAudience(audience) :
                endpoint.Host.EndsWith(".search.azure.us", StringComparison.OrdinalIgnoreCase) ? SearchAudience.AzureGovernment :
                endpoint.Host.EndsWith(".search.azure.cn", StringComparison.OrdinalIgnoreCase) ? SearchAudience.AzureChina :
                SearchAudience.AzurePublicCloud,
        };
        if (transport is not null)
        {
            options.Transport = transport;
        }

        return options;
    }

    private TokenCredential TokenCredential(Configuration configuration)
        => configuration.AccessToken is { } accessToken
            ? new StaticTokenCredential(accessToken)
            : defaultCredential.Value;

    /// <summary>
    /// Presents a caller-supplied access token to the SDK. The token is used verbatim, so its
    /// lifetime is bounded by the deployment.
    /// </summary>
    private sealed class StaticTokenCredential(string accessToken) : TokenCredential
    {
        // The SDK only refreshes on expiry; report a horizon well past any single deployment so
        // the token is never treated as stale mid-deployment.
        private readonly AccessToken token = new(accessToken, DateTimeOffset.UtcNow.AddHours(24));

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
            => token;

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
            => new(token);
    }
}
