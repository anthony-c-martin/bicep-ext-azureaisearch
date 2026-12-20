using Sdk = Azure.Search.Documents.Indexes.Models;

namespace Bicep.Extension.AzureAISearch.Handlers;

public sealed class AliasHandler(SearchClientFactory clientFactory)
    : SearchResourceHandler<SearchAlias, AliasIdentifiers, Sdk.SearchAlias>(clientFactory)
{
    protected override string ResourceKind => "alias";

    protected override AliasIdentifiers GetIdentifiers(SearchAlias properties) => new() { Name = properties.Name };

    protected override async Task<Sdk.SearchAlias> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexClient(configuration).GetAliasAsync(name, cancellationToken);

    protected override async Task<Sdk.SearchAlias> PutAsync(Configuration configuration, Sdk.SearchAlias model, CancellationToken cancellationToken)
        => model.ETag is null
            ? await ClientFactory.CreateIndexClient(configuration).CreateAliasAsync(model, cancellationToken)
            : await ClientFactory.CreateIndexClient(configuration).CreateOrUpdateAliasAsync(model, onlyIfUnchanged: true, cancellationToken);

    protected override async Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexClient(configuration).DeleteAliasAsync(name, matchConditions: null, cancellationToken);

    protected override void Validate(SearchAlias properties)
    {
        if (properties.Indexes.Count != 1)
        {
            throw new SearchExtensionException("InvalidAliasIndexes", $"The alias '{properties.Name}' must point to exactly one index.", "indexes");
        }
    }
}
