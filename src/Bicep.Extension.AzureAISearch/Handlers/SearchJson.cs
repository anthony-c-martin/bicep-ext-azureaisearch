using System.ClientModel.Primitives;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Bicep.Extension.AzureAISearch.Handlers;

/// <summary>
/// Converts between the Bicep models, their REST JSON representation and the Azure SDK models.
/// The Bicep models mirror the REST API property names, so most conversions are a straight JSON
/// round trip; handlers only need to translate the shapes Bicep can't express, such as
/// '@odata.type' discriminators.
/// </summary>
internal static class SearchJson
{
    public const string ODataType = "@odata.type";
    public const string ODataETag = "@odata.etag";

    // Must match the handler serializer options, so enum members round-trip verbatim.
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static JsonObject ToNode<T>(T value)
        => JsonSerializer.SerializeToNode(value, Options)?.AsObject()
            ?? throw new InvalidOperationException($"Unable to serialize '{typeof(T).Name}'.");

    public static T FromNode<T>(JsonObject node, string resourceKind, string name)
    {
        try
        {
            return node.Deserialize<T>(Options)
                ?? throw new InvalidOperationException($"Unable to deserialize '{typeof(T).Name}'.");
        }
        catch (JsonException exception)
        {
            throw new SearchExtensionException(
                "UnsupportedDefinition",
                $"The {resourceKind} '{name}' uses an unsupported setting at '{exception.Path}'.");
        }
    }

    public static TModel ToSdk<TModel>(JsonObject node)
        where TModel : IJsonModel<TModel>
        => ModelReaderWriter.Read<TModel>(BinaryData.FromString(node.ToJsonString()))
            ?? throw new InvalidOperationException($"Unable to read '{typeof(TModel).Name}'.");

    public static JsonObject FromSdk<TModel>(TModel model)
        where TModel : IPersistableModel<TModel>
        => JsonNode.Parse(ModelReaderWriter.Write(model).ToString())?.AsObject()
            ?? throw new InvalidOperationException($"Unable to write '{typeof(TModel).Name}'.");

    /// <summary>Strips null-valued properties, recursively.</summary>
    public static void RemoveNulls(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Where(entry => entry.Value is null).Select(entry => entry.Key).ToList())
                {
                    obj.Remove(key);
                }

                foreach (var entry in obj)
                {
                    RemoveNulls(entry.Value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    RemoveNulls(item);
                }

                break;
        }
    }

    public static IEnumerable<JsonObject> Objects(JsonNode? node)
        => node is JsonArray array ? array.OfType<JsonObject>() : [];

    /// <summary>
    /// Replaces a Bicep 'type' discriminator with the REST '@odata.type' it stands for.
    /// </summary>
    public static void ToODataType<TEnum>(JsonObject? node, IReadOnlyDictionary<TEnum, string> map, string typeProperty = "type")
        where TEnum : struct, Enum
    {
        if (node?[typeProperty] is not { } type)
        {
            return;
        }

        node.Remove(typeProperty);
        node[ODataType] = map[Enum.Parse<TEnum>(type.GetValue<string>())];
    }

    /// <summary>
    /// Replaces a REST '@odata.type' discriminator with the Bicep 'type' it maps to, failing for
    /// discriminators this extension doesn't model.
    /// </summary>
    public static void FromODataType<TEnum>(JsonObject? node, IReadOnlyDictionary<TEnum, string> map, string description, string typeProperty = "type")
        where TEnum : struct, Enum
    {
        if (node?[ODataType] is not { } odataType)
        {
            return;
        }

        var value = odataType.GetValue<string>();
        node.Remove(ODataType);

        var match = map.Where(entry => string.Equals(entry.Value, value, StringComparison.OrdinalIgnoreCase)).ToList();
        node[typeProperty] = match.Count == 1
            ? match[0].Key.ToString()
            : throw new SearchExtensionException("UnsupportedDefinition", $"The {description} type '{value}' isn't supported by this extension.");
    }
}
