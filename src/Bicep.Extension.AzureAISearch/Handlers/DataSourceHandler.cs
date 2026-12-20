using System.Text.Json.Nodes;
using Azure.Search.Documents.Indexes.Models;

namespace Bicep.Extension.AzureAISearch.Handlers;

public sealed class DataSourceHandler(SearchClientFactory clientFactory)
    : SearchResourceHandler<DataSource, DataSourceIdentifiers, SearchIndexerDataSourceConnection>(clientFactory)
{
    private const string UserAssignedIdentityType = "#Microsoft.Azure.Search.DataUserAssignedIdentity";

    private static readonly Dictionary<DataChangeDetectionPolicyType, string> ChangeDetectionTypes = new()
    {
        [DataChangeDetectionPolicyType.HighWaterMark] = "#Microsoft.Azure.Search.HighWaterMarkChangeDetectionPolicy",
        [DataChangeDetectionPolicyType.SqlIntegratedChangeTracking] = "#Microsoft.Azure.Search.SqlIntegratedChangeTrackingPolicy",
    };

    private static readonly Dictionary<DataDeletionDetectionPolicyType, string> DeletionDetectionTypes = new()
    {
        [DataDeletionDetectionPolicyType.SoftDeleteColumn] = "#Microsoft.Azure.Search.SoftDeleteColumnDeletionDetectionPolicy",
        [DataDeletionDetectionPolicyType.NativeBlobSoftDelete] = "#Microsoft.Azure.Search.NativeBlobSoftDeleteDeletionDetectionPolicy",
    };

    protected override string ResourceKind => "data source";

    protected override DataSourceIdentifiers GetIdentifiers(DataSource properties) => new() { Name = properties.Name };

    protected override async Task<SearchIndexerDataSourceConnection> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexerClient(configuration).GetDataSourceConnectionAsync(name, cancellationToken);

    protected override async Task<SearchIndexerDataSourceConnection> PutAsync(Configuration configuration, SearchIndexerDataSourceConnection model, CancellationToken cancellationToken)
        => model.ETag is null
            ? await ClientFactory.CreateIndexerClient(configuration).CreateDataSourceConnectionAsync(model, cancellationToken)
            : await ClientFactory.CreateIndexerClient(configuration).CreateOrUpdateDataSourceConnectionAsync(model, onlyIfUnchanged: true, cancellationToken);

    protected override async Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexerClient(configuration).DeleteDataSourceConnectionAsync(name, cancellationToken);

    protected override void Validate(DataSource properties)
    {
        if (string.IsNullOrEmpty(properties.ConnectionString))
        {
            throw new SearchExtensionException(
                "MissingConnectionString",
                "The 'connectionString' property is required. Use 'ResourceId=<resource id>;' to connect with a managed identity.",
                "connectionString");
        }
    }

    protected override void ToRest(JsonObject node)
    {
        node["credentials"] = new JsonObject { ["connectionString"] = node["connectionString"]?.DeepClone() };
        node.Remove("connectionString");

        if (node["userAssignedIdentity"] is { } identity)
        {
            node["identity"] = new JsonObject
            {
                [SearchJson.ODataType] = UserAssignedIdentityType,
                ["userAssignedIdentity"] = identity.DeepClone(),
            };
            node.Remove("userAssignedIdentity");
        }

        SearchJson.ToODataType(node["dataChangeDetectionPolicy"] as JsonObject, ChangeDetectionTypes);
        SearchJson.ToODataType(node["dataDeletionDetectionPolicy"] as JsonObject, DeletionDetectionTypes);
    }

    protected override void FromRest(JsonObject node)
    {
        // The service never returns the connection string.
        node.Remove("credentials");

        if (node["identity"] is JsonObject identity)
        {
            if (string.Equals(identity[SearchJson.ODataType]?.GetValue<string>(), UserAssignedIdentityType, StringComparison.OrdinalIgnoreCase))
            {
                node["userAssignedIdentity"] = identity["userAssignedIdentity"]?.DeepClone();
                node.Remove("identity");
            }
        }

        SearchJson.FromODataType(node["dataChangeDetectionPolicy"] as JsonObject, ChangeDetectionTypes, "change detection policy");
        SearchJson.FromODataType(node["dataDeletionDetectionPolicy"] as JsonObject, DeletionDetectionTypes, "deletion detection policy");
    }

    protected override void Redact(DataSource properties)
        => properties.ConnectionString = null;
}
