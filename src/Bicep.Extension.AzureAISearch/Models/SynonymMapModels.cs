using Azure.Bicep.Types.Concrete;
using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

public class SynonymMapIdentifiers : ISearchResourceIdentifiers
{
    [TypeProperty("The name of the synonym map.", ObjectTypePropertyFlags.Identifier | ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }
}

[ResourceType("SynonymMap")]
public class SynonymMap : SynonymMapIdentifiers, ISearchResource
{
    [TypeProperty("Synonym rules in Apache Solr format, one rule per entry, e.g. 'USA, United States' or 'Washington, Wash. => WA'.", ObjectTypePropertyFlags.Required)]
    public List<string> Synonyms { get; set; } = [];

    [TypeProperty("The ETag of the synonym map.", ObjectTypePropertyFlags.ReadOnly)]
    public string? ETag { get; set; }
}
