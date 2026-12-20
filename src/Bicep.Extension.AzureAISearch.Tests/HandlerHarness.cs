using System.Text.Json;
using Azure.Core.Pipeline;
using Bicep.Extension.AzureAISearch.Handlers;
using Bicep.Local.Extension.Host.Handlers;
using Bicep.Local.Rpc;

namespace Bicep.Extension.AzureAISearch.Tests;

/// <summary>
/// Helpers for invoking resource handlers through their public <see cref="IResourceHandler"/> entry
/// point, mirroring how the Bicep local-deploy host calls them (JSON in, JSON out).
/// </summary>
public static class HandlerHarness
{
    // The Bicep host exchanges properties/config as camelCase JSON.
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static object DefaultConfig { get; } = new { serviceName = "test-search", apiKey = "test-key" };

    public static SearchClientFactory ClientFactory(FakeSearchService service)
        => new(new HttpClientTransport(new HttpClient(service)));

    public static Task<LocalExtensibilityOperationResponse> PreviewAsync(
        this IResourceHandler handler,
        object properties,
        object? config = null)
        => handler.Preview(Specification(handler, properties, config), CancellationToken.None);

    public static Task<LocalExtensibilityOperationResponse> CreateOrUpdateAsync(
        this IResourceHandler handler,
        object properties,
        object? config = null)
        => handler.CreateOrUpdate(Specification(handler, properties, config), CancellationToken.None);

    public static Task<LocalExtensibilityOperationResponse> GetAsync(this IResourceHandler handler, string name, object? config = null)
        => handler.Get(Reference(handler, name, config), CancellationToken.None);

    public static Task<LocalExtensibilityOperationResponse> DeleteAsync(this IResourceHandler handler, string name, object? config = null)
        => handler.Delete(Reference(handler, name, config), CancellationToken.None);

    public static JsonElement ResourceProperties(this LocalExtensibilityOperationResponse response)
    {
        Assert.IsNull(response.ErrorData, response.ErrorData?.Error?.Message);
        Assert.IsNotNull(response.Resource);
        return JsonSerializer.Deserialize<JsonElement>(response.Resource.Properties);
    }

    public static string ErrorCode(this LocalExtensibilityOperationResponse response)
    {
        Assert.IsNotNull(response.ErrorData, "Expected the operation to fail.");
        return response.ErrorData.Error.Code;
    }

    public static string ErrorMessage(this LocalExtensibilityOperationResponse response)
    {
        Assert.IsNotNull(response.ErrorData, "Expected the operation to fail.");
        return response.ErrorData.Error.Message;
    }

    private static ResourceSpecification Specification(IResourceHandler handler, object properties, object? config)
        => new()
        {
            Type = handler.Type,
            Config = JsonSerializer.Serialize(config ?? DefaultConfig, SerializerOptions),
            Properties = JsonSerializer.Serialize(properties, SerializerOptions),
        };

    private static ResourceReference Reference(IResourceHandler handler, string name, object? config)
        => new()
        {
            Type = handler.Type,
            Config = JsonSerializer.Serialize(config ?? DefaultConfig, SerializerOptions),
            Identifiers = JsonSerializer.Serialize(new { name }, SerializerOptions),
        };
}
