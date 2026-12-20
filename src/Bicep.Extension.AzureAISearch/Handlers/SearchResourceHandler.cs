using System.ClientModel.Primitives;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Azure;
using Bicep.Local.Extension.Host.Handlers;

namespace Bicep.Extension.AzureAISearch.Handlers;

/// <summary>
/// Search creates definitions with POST and replaces existing definitions with conditional PUT.
/// Omitted settings can revert to service defaults.
/// </summary>
/// <typeparam name="TProperties">The Bicep resource model.</typeparam>
/// <typeparam name="TIdentifiers">The Bicep identifiers model.</typeparam>
/// <typeparam name="TModel">The Azure SDK model the resource is stored as.</typeparam>
public abstract class SearchResourceHandler<TProperties, TIdentifiers, TModel>(SearchClientFactory clientFactory)
    : TypedResourceHandler<TProperties, TIdentifiers, Configuration>
    where TProperties : class, ISearchResource
    where TIdentifiers : class, ISearchResourceIdentifiers
    where TModel : class, IJsonModel<TModel>
{
    // The generated Bicep types spell enum members exactly as they are declared in C#, so the
    // serializer must not camelCase them.
    protected override JsonSerializerOptions SerializerOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    protected SearchClientFactory ClientFactory { get; } = clientFactory;

    /// <summary>A lower-case, human readable name for the resource, e.g. "index".</summary>
    protected abstract string ResourceKind { get; }

    protected abstract Task<TModel> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken);

    protected abstract Task<TModel> PutAsync(Configuration configuration, TModel model, CancellationToken cancellationToken);

    protected abstract Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken);

    /// <summary>Checks the declaration for mistakes that can be caught without calling the service.</summary>
    protected virtual void Validate(TProperties properties)
    {
    }

    /// <summary>Rejects declarations the service can't apply to the existing resource.</summary>
    protected virtual void ValidateUpdate(JsonObject existing, JsonObject declared)
    {
    }

    /// <summary>Translates the Bicep JSON into the REST shape.</summary>
    protected virtual void ToRest(JsonObject node)
    {
    }

    /// <summary>Translates the REST JSON into the Bicep shape.</summary>
    protected virtual void FromRest(JsonObject node)
    {
    }

    /// <summary>Clears secrets, so they are never echoed back to the deployment.</summary>
    protected virtual void Redact(TProperties properties)
    {
    }

    protected override Task<ResourceResponse> Preview(ResourceRequest request, CancellationToken cancellationToken)
        => Handle(() =>
        {
            SearchClientFactory.Validate(request.Config);
            SearchJson.ToSdk<TModel>(BuildDefinition(request.Properties));
            Redact(request.Properties);

            return Task.FromResult(GetResponse(request));
        });

    protected override Task<ResourceResponse> CreateOrUpdate(ResourceRequest request, CancellationToken cancellationToken)
        => Handle(async () =>
        {
            var properties = request.Properties;
            var node = BuildDefinition(properties);

            if (await TryGetAsync(request.Config, properties.Name, cancellationToken) is { } existing)
            {
                var current = SearchJson.FromSdk(existing);
                ReadProperties(current, properties.Name);
                ValidateUpdate(current, node);
                var etag = current[SearchJson.ODataETag]?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(etag) || etag == "*")
                {
                    throw new SearchExtensionException("MissingETag", $"Cannot safely update {ResourceKind} '{properties.Name}' without a specific ETag.");
                }

                node[SearchJson.ODataETag] = etag;
            }

            var result = await PutAsync(request.Config, SearchJson.ToSdk<TModel>(node), cancellationToken);

            // Echo the declaration, taking only the service-assigned ETag from the result.
            properties.ETag = SearchJson.FromSdk(result)[SearchJson.ODataETag]?.GetValue<string>();
            Redact(properties);

            return GetResponse(request);
        });

    protected override Task<ResourceResponse> Get(ReferenceRequest request, CancellationToken cancellationToken)
        => Handle(async () =>
        {
            var name = request.Identifiers.Name;
            var existing = await TryGetAsync(request.Config, name, cancellationToken)
                ?? throw new SearchExtensionException("ResourceNotFound", $"The {ResourceKind} '{name}' was not found.", "name");

            return GetResponse(request, ReadProperties(SearchJson.FromSdk(existing), name));
        });

    private TProperties ReadProperties(JsonObject current, string name)
    {
        var node = current.DeepClone().AsObject();
        node.Remove(SearchJson.ODataETag);
        node.Remove("@odata.context");
        SearchJson.RemoveNulls(node);
        FromRest(node);
        var properties = SearchJson.FromNode<TProperties>(node, ResourceKind, name);
        properties.ETag = current[SearchJson.ODataETag]?.GetValue<string>();
        Redact(properties);
        return properties;
    }

    protected override Task<ResourceResponse> Delete(ReferenceRequest request, CancellationToken cancellationToken)
        => Handle(async () =>
        {
            try
            {
                await DeleteAsync(request.Config, request.Identifiers.Name, cancellationToken);
            }
            catch (RequestFailedException exception) when (exception.Status == 404)
            {
                // Already gone; deletion is idempotent.
            }

            return GetResponse(request, null);
        });

    internal JsonObject BuildDefinition(TProperties properties)
    {
        if (string.IsNullOrWhiteSpace(properties.Name))
        {
            throw new SearchExtensionException("InvalidName", $"The {ResourceKind} name is required.", "name");
        }

        Validate(properties);

        var node = SearchJson.ToNode(properties);
        node.Remove("eTag");
        ToRest(node);

        return node;
    }

    private async Task<TModel?> TryGetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
    {
        try
        {
            return await GetAsync(configuration, name, cancellationToken);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }

    private static async Task<ResourceResponse> Handle(Func<Task<ResourceResponse>> operation)
    {
        try
        {
            return await operation();
        }
        catch (RequestFailedException exception)
        {
            var (code, message) = ServiceError(exception);
            throw new ResourceErrorException(code, message);
        }
        catch (SearchExtensionException exception)
        {
            throw new ResourceErrorException(exception.Code, exception.Message, exception.Target);
        }
        catch (Azure.Identity.AuthenticationFailedException)
        {
            throw new ResourceErrorException("AuthenticationFailed", "Unable to acquire a Search token. Check your Azure login and credential configuration.");
        }
        catch (AggregateException exception) when (exception.Flatten().InnerExceptions.All(e => e is RequestFailedException or HttpRequestException or TimeoutException))
        {
            throw new ResourceErrorException("ServiceUnavailable", "Search retries exhausted. Check the endpoint and network access.");
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            throw new ResourceErrorException("ServiceUnavailable", "Cannot reach Search. Check the endpoint and network access.");
        }
        catch (Exception exception) when (exception is JsonException or FormatException or ArgumentException)
        {
            throw new ResourceErrorException("InvalidDefinition", "Check the resource properties, formats and field names.");
        }
        catch (InvalidOperationException exception)
        {
            throw new ResourceErrorException("InvalidConfiguration", exception.Message);
        }
    }

    // Service messages can echo submitted values. Only expose status and diagnostic codes.
    private static (string Code, string Message) ServiceError(RequestFailedException exception)
    {
        var detail = string.IsNullOrWhiteSpace(exception.ErrorCode) ? $"HTTP {exception.Status}" : $"HTTP {exception.Status}, {exception.ErrorCode}";
        return exception.Status switch
        {
            401 => ("AuthenticationFailed", "Check the Search credential and token audience (HTTP 401)."),
            403 => ("AuthorizationFailed", "Check Search Service Contributor access, admin key permissions and network rules (HTTP 403)."),
            409 or 412 => ("ConcurrentModification", $"Search reported a conflict. Review the current definition before retrying (HTTP {exception.Status})."),
            0 or 408 or 429 or >= 500 => ("ServiceUnavailable", $"Search is unavailable or throttled. Check connectivity and retry (status {exception.Status})."),
            400 or 422 => ("InvalidDefinition", $"Search rejected the definition. Check the resource settings ({detail})."),
            _ => ($"SearchApiError{exception.Status}", $"Search request failed ({detail})."),
        };
    }
}
