using Azure.Bicep.Types.Concrete;
using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

public class DataSourceIdentifiers : ISearchResourceIdentifiers
{
    [TypeProperty("The name of the data source connection.", ObjectTypePropertyFlags.Identifier | ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }
}

public enum DataSourceType
{
    azureblob,
    adlsgen2,
    azuretable,
    azuresql,
    cosmosdb,
    mysql,
    onelake,
}

[ResourceType("DataSource")]
public class DataSource : DataSourceIdentifiers, ISearchResource
{
    [TypeProperty("The type of the data source.", ObjectTypePropertyFlags.Required)]
    public DataSourceType Type { get; set; }

    [TypeProperty("The connection string. Use 'ResourceId=<resource id>;' to connect with the search service's managed identity rather than a key. Never returned by the service.", ObjectTypePropertyFlags.Required | ObjectTypePropertyFlags.WriteOnly, isSecure: true)]
    public string? ConnectionString { get; set; }

    [TypeProperty("The container, table, collection or view to index.", ObjectTypePropertyFlags.Required)]
    public required DataSourceContainer Container { get; set; }

    [TypeProperty("A description of the data source.")]
    public string? Description { get; set; }

    [TypeProperty("The resource ID of a user-assigned managed identity to connect with. Omit to use the system-assigned identity, or a key in the connection string.")]
    public string? UserAssignedIdentity { get; set; }

    [TypeProperty("How the indexer detects changed rows.")]
    public DataChangeDetectionPolicy? DataChangeDetectionPolicy { get; set; }

    [TypeProperty("How the indexer detects deleted rows.")]
    public DataDeletionDetectionPolicy? DataDeletionDetectionPolicy { get; set; }

    [TypeProperty("The ETag of the data source.", ObjectTypePropertyFlags.ReadOnly)]
    public string? ETag { get; set; }
}

public class DataSourceContainer
{
    [TypeProperty("The name of the container, table, collection or view.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("A query applied to the container, e.g. a blob virtual folder or a Cosmos DB query.")]
    public string? Query { get; set; }
}

public enum DataChangeDetectionPolicyType
{
    HighWaterMark,
    SqlIntegratedChangeTracking,
}

public class DataChangeDetectionPolicy
{
    [TypeProperty("The change detection policy.", ObjectTypePropertyFlags.Required)]
    public DataChangeDetectionPolicyType Type { get; set; }

    [TypeProperty("The high water mark column, for the 'HighWaterMark' policy.")]
    public string? HighWaterMarkColumnName { get; set; }
}

public enum DataDeletionDetectionPolicyType
{
    SoftDeleteColumn,
    NativeBlobSoftDelete,
}

public class DataDeletionDetectionPolicy
{
    [TypeProperty("The deletion detection policy.", ObjectTypePropertyFlags.Required)]
    public DataDeletionDetectionPolicyType Type { get; set; }

    [TypeProperty("The column marking deleted rows, for the 'SoftDeleteColumn' policy.")]
    public string? SoftDeleteColumnName { get; set; }

    [TypeProperty("The value marking a row as deleted, for the 'SoftDeleteColumn' policy.")]
    public string? SoftDeleteMarkerValue { get; set; }
}
