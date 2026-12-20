namespace Bicep.Extension.AzureAISearch.Models;

public interface ISearchResourceIdentifiers
{
    string Name { get; }
}

public interface ISearchResource : ISearchResourceIdentifiers
{
    string? ETag { get; set; }
}
