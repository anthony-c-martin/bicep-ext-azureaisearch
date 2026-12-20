using System.Text.Json.Nodes;
using Azure.Search.Documents.Indexes.Models;

namespace Bicep.Extension.AzureAISearch.Handlers;

public sealed class IndexerHandler(SearchClientFactory clientFactory)
    : SearchResourceHandler<Indexer, IndexerIdentifiers, SearchIndexer>(clientFactory)
{
    private static readonly string[] MappingFunctionParameters =
    [
        "useHttpServerUtilityUrlTokenEncode",
        "useHttpServerUtilityUrlTokenDecode",
        "delimiter",
        "position",
    ];

    protected override string ResourceKind => "indexer";

    protected override IndexerIdentifiers GetIdentifiers(Indexer properties) => new() { Name = properties.Name };

    protected override async Task<SearchIndexer> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexerClient(configuration).GetIndexerAsync(name, cancellationToken);

    protected override async Task<SearchIndexer> PutAsync(Configuration configuration, SearchIndexer model, CancellationToken cancellationToken)
        => model.ETag is null
            ? await ClientFactory.CreateIndexerClient(configuration).CreateIndexerAsync(model, cancellationToken)
            : await ClientFactory.CreateIndexerClient(configuration).CreateOrUpdateIndexerAsync(model, onlyIfUnchanged: true, cancellationToken);

    protected override async Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexerClient(configuration).DeleteIndexerAsync(name, cancellationToken);

    // Mapping function parameters are flattened onto the function in Bicep, because the REST
    // 'parameters' bag mixes value types.
    protected override void ToRest(JsonObject node)
    {
        foreach (var function in MappingFunctions(node))
        {
            var parameters = new JsonObject();

            foreach (var parameter in MappingFunctionParameters)
            {
                if (function[parameter] is { } value)
                {
                    parameters[parameter] = value.DeepClone();
                    function.Remove(parameter);
                }
            }

            if (parameters.Count > 0)
            {
                function["parameters"] = parameters;
            }
        }
    }

    protected override void FromRest(JsonObject node)
    {
        foreach (var function in MappingFunctions(node))
        {
            if (function["parameters"] is JsonObject parameters)
            {
                foreach (var parameter in MappingFunctionParameters)
                {
                    if (parameters[parameter] is { } value)
                    {
                        function[parameter] = value.DeepClone();
                        parameters.Remove(parameter);
                    }
                }
            }

            if (function["parameters"] is JsonObject { Count: 0 })
            {
                function.Remove("parameters");
            }
        }
    }

    private static IEnumerable<JsonObject> MappingFunctions(JsonObject node)
        => SearchJson.Objects(node["fieldMappings"])
            .Concat(SearchJson.Objects(node["outputFieldMappings"]))
            .Select(mapping => mapping["mappingFunction"])
            .OfType<JsonObject>();
}
