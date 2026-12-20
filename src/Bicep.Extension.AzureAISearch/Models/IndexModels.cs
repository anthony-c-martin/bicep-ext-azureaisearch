using Azure.Bicep.Types.Concrete;
using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

public class IndexIdentifiers : ISearchResourceIdentifiers
{
    [TypeProperty("The name of the index.", ObjectTypePropertyFlags.Identifier | ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }
}

[ResourceType("Index")]
public class SearchIndex : IndexIdentifiers, ISearchResource
{
    [TypeProperty("The fields of the index. Existing fields can't be removed, and most of their attributes can't be changed: create a new index and repoint an Alias at it instead.", ObjectTypePropertyFlags.Required)]
    public List<IndexField> Fields { get; set; } = [];

    [TypeProperty("A description of the index.")]
    public string? Description { get; set; }

    [TypeProperty("Suggesters used for autocomplete and suggestions.")]
    public List<IndexSuggester>? Suggesters { get; set; }

    [TypeProperty("Cross-origin resource sharing (CORS) options for the index.")]
    public IndexCorsOptions? CorsOptions { get; set; }

    [TypeProperty("Semantic ranker configuration.")]
    public SemanticSettings? Semantic { get; set; }

    [TypeProperty("Vector search configuration: algorithms, profiles, vectorizers and compressions.")]
    public VectorSearchSettings? VectorSearch { get; set; }

    [TypeProperty("The ETag of the index.", ObjectTypePropertyFlags.ReadOnly)]
    public string? ETag { get; set; }
}

public abstract class IndexFieldBase
{
    [TypeProperty("The name of the field.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The EDM data type of the field, e.g. 'Edm.String', 'Edm.Int32', 'Edm.Boolean', 'Edm.DateTimeOffset', 'Edm.GeographyPoint', 'Edm.ComplexType', 'Collection(Edm.String)', 'Collection(Edm.Single)' or 'Collection(Edm.ComplexType)'.", ObjectTypePropertyFlags.Required)]
    public required string Type { get; set; }

    [TypeProperty("Whether the field uniquely identifies documents. Exactly one top-level 'Edm.String' field must be the key.")]
    public bool? Key { get; set; }

    [TypeProperty("Whether the field is full-text searchable. Vector fields must be searchable.")]
    public bool? Searchable { get; set; }

    [TypeProperty("Whether the field can be referenced in filters.")]
    public bool? Filterable { get; set; }

    [TypeProperty("Whether the field can be used to sort results.")]
    public bool? Sortable { get; set; }

    [TypeProperty("Whether the field can be used in facet queries.")]
    public bool? Facetable { get; set; }

    [TypeProperty("Whether the field is returned in search results. Can be changed on an existing field.")]
    public bool? Retrievable { get; set; }

    [TypeProperty("Whether the field is persisted so it can be retrieved. Set to false on vector fields to reduce storage.")]
    public bool? Stored { get; set; }

    [TypeProperty("The analyzer used at both indexing and query time, e.g. 'en.microsoft'.")]
    public string? Analyzer { get; set; }

    [TypeProperty("The analyzer used at query time. Can be changed on an existing field.")]
    public string? SearchAnalyzer { get; set; }

    [TypeProperty("The analyzer used at indexing time.")]
    public string? IndexAnalyzer { get; set; }

    [TypeProperty("The normalizer used for filtering, sorting and faceting.")]
    public string? Normalizer { get; set; }

    [TypeProperty("The names of synonym maps applied to this field. Can be changed on an existing field.")]
    public List<string>? SynonymMaps { get; set; }

    [TypeProperty("The dimensionality of a vector field.")]
    public int? Dimensions { get; set; }

    [TypeProperty("The name of the vector search profile used by a vector field.")]
    public string? VectorSearchProfile { get; set; }

    [TypeProperty("The encoding format of a vector field, e.g. 'packedBit'.")]
    public string? VectorEncoding { get; set; }
}

public class IndexField : IndexFieldBase
{
    [TypeProperty("The sub-fields of an 'Edm.ComplexType' or 'Collection(Edm.ComplexType)' field.")]
    public List<IndexSubField>? Fields { get; set; }
}

public class IndexSubField : IndexFieldBase
{
    [TypeProperty("The sub-fields of an 'Edm.ComplexType' or 'Collection(Edm.ComplexType)' field.")]
    public List<IndexLeafField>? Fields { get; set; }
}

/// <summary>
/// The Bicep type system can't express recursive types, so complex fields nest to a fixed depth.
/// </summary>
public class IndexLeafField : IndexFieldBase
{
}

public class IndexSuggester
{
    [TypeProperty("The name of the suggester.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The fields the suggester applies to.", ObjectTypePropertyFlags.Required)]
    public List<string> SourceFields { get; set; } = [];
}

public class IndexCorsOptions
{
    [TypeProperty("The origins allowed to call the index, or '*' for all origins.", ObjectTypePropertyFlags.Required)]
    public List<string> AllowedOrigins { get; set; } = [];

    [TypeProperty("How long browsers should cache CORS preflight responses, in seconds.")]
    public int? MaxAgeInSeconds { get; set; }
}

public class SemanticSettings
{
    [TypeProperty("The semantic configuration used by default when a query doesn't name one.")]
    public string? DefaultConfiguration { get; set; }

    [TypeProperty("The semantic configurations of the index.")]
    public List<SemanticConfiguration>? Configurations { get; set; }
}

public class SemanticConfiguration
{
    [TypeProperty("The name of the semantic configuration.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The fields used for semantic ranking, captions and answers.", ObjectTypePropertyFlags.Required)]
    public required SemanticPrioritizedFields PrioritizedFields { get; set; }
}

public class SemanticPrioritizedFields
{
    [TypeProperty("The field holding the document title.")]
    public SemanticField? TitleField { get; set; }

    [TypeProperty("The fields holding the document content, in priority order.")]
    public List<SemanticField>? PrioritizedContentFields { get; set; }

    [TypeProperty("The fields holding document keywords, in priority order.")]
    public List<SemanticField>? PrioritizedKeywordsFields { get; set; }
}

public class SemanticField
{
    [TypeProperty("The name of the field.", ObjectTypePropertyFlags.Required)]
    public required string FieldName { get; set; }
}

public class VectorSearchSettings
{
    [TypeProperty("The algorithms used to index and query vectors.")]
    public List<VectorSearchAlgorithm>? Algorithms { get; set; }

    [TypeProperty("Profiles combining an algorithm with an optional vectorizer and compression. Vector fields reference a profile by name.")]
    public List<VectorSearchProfile>? Profiles { get; set; }

    [TypeProperty("Vectorizers that embed text queries at query time.")]
    public List<VectorSearchVectorizer>? Vectorizers { get; set; }

    [TypeProperty("Compressions that reduce the size of vector indexes.")]
    public List<VectorSearchCompression>? Compressions { get; set; }
}

public enum VectorSearchAlgorithmKind
{
    hnsw,
    exhaustiveKnn,
}

public enum VectorSearchMetric
{
    cosine,
    euclidean,
    dotProduct,
    hamming,
}

public class VectorSearchAlgorithm
{
    [TypeProperty("The name of the algorithm configuration.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The algorithm.", ObjectTypePropertyFlags.Required)]
    public VectorSearchAlgorithmKind Kind { get; set; }

    [TypeProperty("Parameters for the 'hnsw' algorithm.")]
    public HnswParameters? HnswParameters { get; set; }

    [TypeProperty("Parameters for the 'exhaustiveKnn' algorithm.")]
    public ExhaustiveKnnParameters? ExhaustiveKnnParameters { get; set; }
}

public class HnswParameters
{
    [TypeProperty("The number of bi-directional links created for each new element during construction (4-10).")]
    public int? M { get; set; }

    [TypeProperty("The size of the dynamic candidate list used during indexing (100-1000).")]
    public int? EfConstruction { get; set; }

    [TypeProperty("The size of the dynamic candidate list used during search (100-1000).")]
    public int? EfSearch { get; set; }

    [TypeProperty("The similarity metric.")]
    public VectorSearchMetric? Metric { get; set; }
}

public class ExhaustiveKnnParameters
{
    [TypeProperty("The similarity metric.")]
    public VectorSearchMetric? Metric { get; set; }
}

public class VectorSearchProfile
{
    [TypeProperty("The name of the profile.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The name of the algorithm configuration to use.", ObjectTypePropertyFlags.Required)]
    public required string Algorithm { get; set; }

    [TypeProperty("The name of the vectorizer to use.")]
    public string? Vectorizer { get; set; }

    [TypeProperty("The name of the compression to use.")]
    public string? Compression { get; set; }
}

public enum VectorSearchVectorizerKind
{
    azureOpenAI,
    customWebApi,
}

public class VectorSearchVectorizer
{
    [TypeProperty("The name of the vectorizer.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The kind of vectorizer.", ObjectTypePropertyFlags.Required)]
    public VectorSearchVectorizerKind Kind { get; set; }

    [TypeProperty("Parameters for the 'azureOpenAI' vectorizer.")]
    public AzureOpenAIVectorizerParameters? AzureOpenAIParameters { get; set; }

    [TypeProperty("Parameters for the 'customWebApi' vectorizer.")]
    public CustomWebApiVectorizerParameters? CustomWebApiParameters { get; set; }
}

public class AzureOpenAIVectorizerParameters
{
    [TypeProperty("The Azure OpenAI resource URI, e.g. 'https://my-openai.openai.azure.com'.")]
    public string? ResourceUri { get; set; }

    [TypeProperty("The embedding model deployment name.")]
    public string? DeploymentId { get; set; }

    [TypeProperty("The embedding model name, e.g. 'text-embedding-3-small'.")]
    public string? ModelName { get; set; }

    [TypeProperty("An Azure OpenAI API key. Omit to use the search service's managed identity.", ObjectTypePropertyFlags.WriteOnly, isSecure: true)]
    public string? ApiKey { get; set; }
}

public class CustomWebApiVectorizerParameters
{
    [TypeProperty("The URI of the Web API.")]
    public string? Uri { get; set; }

    [TypeProperty("Headers sent with each request. Prefer managed identity for authentication.", ObjectTypePropertyFlags.WriteOnly)]
    public Dictionary<string, string>? HttpHeaders { get; set; }

    [TypeProperty("The HTTP method, e.g. 'POST'.")]
    public string? HttpMethod { get; set; }

    [TypeProperty("The request timeout, as an ISO 8601 duration, e.g. 'PT30S'.")]
    public string? Timeout { get; set; }

    [TypeProperty("The application ID or resource ID to request a managed identity token for.")]
    public string? AuthResourceId { get; set; }
}

public enum VectorSearchCompressionKind
{
    scalarQuantization,
    binaryQuantization,
}

public enum VectorSearchRescoreStorageMethod
{
    preserveOriginals,
    discardOriginals,
}

public enum VectorSearchQuantizedDataType
{
    int8,
}

public class VectorSearchCompression
{
    [TypeProperty("The name of the compression.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The kind of compression.", ObjectTypePropertyFlags.Required)]
    public VectorSearchCompressionKind Kind { get; set; }

    [TypeProperty("The number of dimensions to truncate vectors to (Matryoshka representation learning).")]
    public int? TruncationDimension { get; set; }

    [TypeProperty("Options for rescoring with the original, uncompressed vectors.")]
    public VectorSearchRescoringOptions? RescoringOptions { get; set; }

    [TypeProperty("Parameters for the 'scalarQuantization' compression.")]
    public ScalarQuantizationParameters? ScalarQuantizationParameters { get; set; }
}

public class VectorSearchRescoringOptions
{
    [TypeProperty("Whether to rescore results with the original vectors.")]
    public bool? EnableRescoring { get; set; }

    [TypeProperty("Whether to keep the original vectors after compression.")]
    public VectorSearchRescoreStorageMethod? RescoreStorageMethod { get; set; }
}

public class ScalarQuantizationParameters
{
    [TypeProperty("The quantized data type.")]
    public VectorSearchQuantizedDataType? QuantizedDataType { get; set; }
}
