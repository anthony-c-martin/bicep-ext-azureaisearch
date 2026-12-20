using System.ClientModel.Primitives;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Azure;
using Bicep.Local.Extension.Host.Handlers;

namespace Bicep.Extension.AzureAISearch.Handlers;

/// <summary>
/// Shared implementation for resources that are declared in full and stored with a single PUT,
/// which is true of every Azure AI Search definition: the declaration is authoritative, and any
/// setting it omits is reset to the service default.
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

    protected virtual bool NeedsExistingDefinition => false;

    protected override Task<ResourceResponse> Preview(ResourceRequest request, CancellationToken cancellationToken)
        => Handle(() =>
        {
            SearchClientFactory.Validate(request.Config);
            BuildModel(request.Properties);
            Redact(request.Properties);

            return Task.FromResult(GetResponse(request));
        });

    protected override Task<ResourceResponse> CreateOrUpdate(ResourceRequest request, CancellationToken cancellationToken)
        => Handle(async () =>
        {
            var properties = request.Properties;
            var (node, model) = BuildModel(properties);

            if (NeedsExistingDefinition && await TryGetAsync(request.Config, properties.Name, cancellationToken) is { } existing)
            {
                ValidateUpdate(SearchJson.FromSdk(existing), node);
            }

            var result = await PutAsync(request.Config, model, cancellationToken);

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

            var node = SearchJson.FromSdk(existing);
            var etag = node[SearchJson.ODataETag]?.GetValue<string>();
            node.Remove(SearchJson.ODataETag);
            SearchJson.RemoveNulls(node);
            FromRest(node);

            var properties = SearchJson.FromNode<TProperties>(node, ResourceKind, name);
            properties.ETag = etag;
            Redact(properties);

            return GetResponse(request, properties);
        });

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

    /// <summary>Builds the REST JSON and SDK model for a declaration, validating it on the way.</summary>
    internal (JsonObject Node, TModel Model) BuildModel(TProperties properties)
    {
        if (string.IsNullOrWhiteSpace(properties.Name))
        {
            throw new SearchExtensionException("InvalidName", $"The {ResourceKind} name is required.", "name");
        }

        Validate(properties);

        var node = SearchJson.ToNode(properties);
        node.Remove("eTag");
        ToRest(node);

        return (node, SearchJson.ToSdk<TModel>(node));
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
        catch (InvalidOperationException exception)
        {
            throw new ResourceErrorException("InvalidConfiguration", exception.Message);
        }
        catch (ResourceErrorException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new ResourceErrorException(
                "UnhandledException",
                exception.Message,
                details:
                [
                    new ErrorDetail
                    {
                        Code = exception.GetType().Name,
                        Message = exception.ToString(),
                    }
                ]);
        }
    }

    /// <summary>
    /// The search service reports errors as '{ "error": { "code", "message" } }', usually with an
    /// empty code, so prefer its message over the SDK's verbose formatting.
    /// </summary>
    private static (string Code, string Message) ServiceError(RequestFailedException exception)
    {
        string? code = exception.ErrorCode;
        string? message = null;

        try
        {
            if (exception.GetRawResponse()?.Content is { } content
                && JsonNode.Parse(content.ToString())?["error"] is JsonObject error)
            {
                code = string.IsNullOrEmpty(code) ? error["code"]?.GetValue<string>() : code;
                message = error["message"]?.GetValue<string>();
            }
        }
        catch (JsonException)
        {
        }

        return (
            string.IsNullOrEmpty(code) ? $"SearchApiError{exception.Status}" : code,
            string.IsNullOrEmpty(message) ? exception.Message : $"{message} (HTTP {exception.Status})");
    }
}
