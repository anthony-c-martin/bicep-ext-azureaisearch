using System.Text.Json.Nodes;
using Sdk = Azure.Search.Documents.Indexes.Models;

namespace Bicep.Extension.AzureAISearch.Handlers;

public sealed class IndexHandler(SearchClientFactory clientFactory)
    : SearchResourceHandler<SearchIndex, IndexIdentifiers, Sdk.SearchIndex>(clientFactory)
{
    // Attributes the service can't change on an existing field. Retrievable, searchAnalyzer and
    // synonymMaps are the exceptions, so they are deliberately absent.
    private static readonly string[] ImmutableFieldAttributes =
    [
        "type",
        "key",
        "searchable",
        "filterable",
        "sortable",
        "facetable",
        "stored",
        "analyzer",
        "indexAnalyzer",
        "normalizer",
        "dimensions",
        "vectorEncoding",
    ];

    protected override string ResourceKind => "index";

    protected override IndexIdentifiers GetIdentifiers(SearchIndex properties) => new() { Name = properties.Name };

    protected override async Task<Sdk.SearchIndex> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexClient(configuration).GetIndexAsync(name, cancellationToken);

    protected override async Task<Sdk.SearchIndex> PutAsync(Configuration configuration, Sdk.SearchIndex model, CancellationToken cancellationToken)
        => model.ETag is null
            ? await ClientFactory.CreateIndexClient(configuration).CreateIndexAsync(model, cancellationToken)
            : await ClientFactory.CreateIndexClient(configuration).CreateOrUpdateIndexAsync(model, allowIndexDowntime: false, onlyIfUnchanged: true, cancellationToken);

    protected override async Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexClient(configuration).DeleteIndexAsync(name, cancellationToken);

    protected override void Validate(SearchIndex properties)
    {
        var keys = properties.Fields.Where(field => field.Key == true).ToList();

        if (keys.Count != 1 || !string.Equals(keys[0].Type, "Edm.String", StringComparison.Ordinal))
        {
            throw new SearchExtensionException(
                "InvalidKeyField",
                $"The index '{properties.Name}' must have exactly one top-level 'Edm.String' field with 'key: true'.",
                "fields");
        }
    }

    protected override void ToRest(JsonObject node)
    {
        // 'analyzingInfixMatching' is the only mode the service supports.
        foreach (var suggester in SearchJson.Objects(node["suggesters"]))
        {
            suggester["searchMode"] = "analyzingInfixMatching";
        }
    }

    protected override void FromRest(JsonObject node)
    {
        foreach (var key in new[] { "scoringProfiles", "analyzers", "normalizers", "tokenizers", "tokenFilters", "charFilters" })
        {
            if (node[key] is JsonArray { Count: 0 })
            {
                node.Remove(key);
            }
        }

        if (node["similarity"] is JsonObject { Count: 1 } similarity &&
            similarity[SearchJson.ODataType]?.GetValue<string>() == "#Microsoft.Azure.Search.BM25Similarity")
        {
            node.Remove("similarity");
        }

        foreach (var suggester in SearchJson.Objects(node["suggesters"]))
        {
            suggester.Remove("searchMode");
        }
    }

    protected override void Redact(SearchIndex properties)
    {
        foreach (var vectorizer in properties.VectorSearch?.Vectorizers ?? [])
        {
            vectorizer.AzureOpenAIParameters?.ApiKey = null;
            vectorizer.CustomWebApiParameters?.HttpHeaders = null;
        }
    }

    /// <summary>
    /// The service can't remove fields or change most field attributes in place. Fail with every
    /// incompatible change listed, rather than leave the user to fix them one rejection at a time,
    /// and never fall back to deleting the index: that would also delete its documents.
    /// </summary>
    protected override void ValidateUpdate(JsonObject existing, JsonObject declared)
    {
        var problems = new List<string>();
        CollectIncompatibleChanges(existing["fields"], declared["fields"], prefix: "", problems);

        if (problems.Count > 0)
        {
            throw new SearchExtensionException(
                "IncompatibleIndexChange",
                $"The index '{declared["name"]}' can't be updated in place: {string.Join("; ", problems)}. "
                    + "Create a new index (e.g. with a versioned name) and repoint an Alias at it, or delete the index and redeploy, which also deletes its documents.",
                "fields");
        }
    }

    private static void CollectIncompatibleChanges(JsonNode? existingFields, JsonNode? declaredFields, string prefix, List<string> problems)
    {
        var declaredByName = SearchJson.Objects(declaredFields)
            .Where(field => field["name"] is not null)
            .ToDictionary(field => field["name"]!.GetValue<string>(), StringComparer.Ordinal);

        foreach (var existing in SearchJson.Objects(existingFields))
        {
            var name = existing["name"]?.GetValue<string>() ?? string.Empty;
            var path = prefix + name;

            if (!declaredByName.TryGetValue(name, out var declared))
            {
                problems.Add($"field '{path}' would be removed");
                continue;
            }

            foreach (var attribute in ImmutableFieldAttributes)
            {
                // An undeclared attribute takes the service default, which the service validates.
                if (declared[attribute] is not { } declaredValue || JsonNode.DeepEquals(declaredValue, existing[attribute]))
                {
                    continue;
                }

                var current = existing[attribute] is { } existingValue ? existingValue.ToJsonString() : "unset";
                problems.Add($"field '{path}' changes '{attribute}' from {current} to {declaredValue.ToJsonString()}");
            }

            CollectIncompatibleChanges(existing["fields"], declared["fields"], path + "/", problems);
        }
    }
}
