using Azure.Bicep.Types.Concrete;
using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

public class AliasIdentifiers : ISearchResourceIdentifiers
{
    [TypeProperty("The name of the alias. Queries can target an alias in place of an index name.", ObjectTypePropertyFlags.Identifier | ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }
}

[ResourceType("Alias")]
public class SearchAlias : AliasIdentifiers, ISearchResource
{
    [TypeProperty("The index the alias points to. Exactly one index is supported; change it to swap indexes without changing clients.", ObjectTypePropertyFlags.Required)]
    public List<string> Indexes { get; set; } = [];

    [TypeProperty("The ETag of the alias.", ObjectTypePropertyFlags.ReadOnly)]
    public string? ETag { get; set; }
}
