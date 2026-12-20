using System.Text.Json.Nodes;
using Sdk = Azure.Search.Documents.Indexes.Models;

namespace Bicep.Extension.AzureAISearch.Handlers;

public sealed class SynonymMapHandler(SearchClientFactory clientFactory)
    : SearchResourceHandler<SynonymMap, SynonymMapIdentifiers, Sdk.SynonymMap>(clientFactory)
{
    protected override string ResourceKind => "synonym map";

    protected override SynonymMapIdentifiers GetIdentifiers(SynonymMap properties) => new() { Name = properties.Name };

    protected override async Task<Sdk.SynonymMap> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexClient(configuration).GetSynonymMapAsync(name, cancellationToken);

    protected override async Task<Sdk.SynonymMap> PutAsync(Configuration configuration, Sdk.SynonymMap model, CancellationToken cancellationToken)
        => model.ETag is null
            ? await ClientFactory.CreateIndexClient(configuration).CreateSynonymMapAsync(model, cancellationToken)
            : await ClientFactory.CreateIndexClient(configuration).CreateOrUpdateSynonymMapAsync(model, onlyIfUnchanged: true, cancellationToken);

    protected override async Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexClient(configuration).DeleteSynonymMapAsync(name, cancellationToken);

    protected override void Validate(SynonymMap properties)
    {
        if (properties.Synonyms.Any(rule => rule.Contains('\n', StringComparison.Ordinal) || rule.Contains('\r', StringComparison.Ordinal)))
        {
            throw new SearchExtensionException("InvalidSynonymRule", "Each synonym rule must be a single line; declare one rule per entry.", "synonyms");
        }
    }

    // The service stores the rules as one newline-separated string in Solr format.
    protected override void ToRest(JsonObject node)
    {
        var rules = node["synonyms"] is JsonArray array
            ? array.Select(rule => rule?.GetValue<string>()).OfType<string>()
            : [];

        node["format"] = "solr";
        node["synonyms"] = string.Join('\n', rules);
    }

    protected override void FromRest(JsonObject node)
    {
        node.Remove("format");

        var rules = node["synonyms"]?.GetValue<string>() ?? string.Empty;
        node["synonyms"] = new JsonArray(rules
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(rule => (JsonNode?)JsonValue.Create(rule))
            .ToArray());
    }
}
