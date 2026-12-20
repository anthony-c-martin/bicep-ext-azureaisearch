using Azure.Bicep.Types.Concrete;
using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

public class IndexerIdentifiers : ISearchResourceIdentifiers
{
    [TypeProperty("The name of the indexer.", ObjectTypePropertyFlags.Identifier | ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }
}

[ResourceType("Indexer")]
public class Indexer : IndexerIdentifiers, ISearchResource
{
    [TypeProperty("The name of the data source to read from.", ObjectTypePropertyFlags.Required)]
    public required string DataSourceName { get; set; }

    [TypeProperty("The name of the index to write to.", ObjectTypePropertyFlags.Required)]
    public required string TargetIndexName { get; set; }

    [TypeProperty("The name of the skillset to enrich documents with.")]
    public string? SkillsetName { get; set; }

    [TypeProperty("A description of the indexer.")]
    public string? Description { get; set; }

    [TypeProperty("Whether the indexer is disabled. The service runs a new, enabled indexer immediately after it is created.")]
    public bool? Disabled { get; set; }

    [TypeProperty("The schedule the indexer runs on. Omit to only run on demand.")]
    public IndexingSchedule? Schedule { get; set; }

    [TypeProperty("Execution parameters.")]
    public IndexingParameters? Parameters { get; set; }

    [TypeProperty("Mappings from data source fields to index fields.")]
    public List<FieldMapping>? FieldMappings { get; set; }

    [TypeProperty("Mappings from skillset outputs to index fields.")]
    public List<FieldMapping>? OutputFieldMappings { get; set; }

    [TypeProperty("The ETag of the indexer.", ObjectTypePropertyFlags.ReadOnly)]
    public string? ETag { get; set; }
}

public class IndexingSchedule
{
    [TypeProperty("The interval between runs, as an ISO 8601 duration between 'PT5M' and 'P1D'.", ObjectTypePropertyFlags.Required)]
    public required string Interval { get; set; }

    [TypeProperty("When the schedule starts, as an ISO 8601 date and time.")]
    public string? StartTime { get; set; }
}

public class IndexingParameters
{
    [TypeProperty("The number of items read and indexed in each batch.")]
    public int? BatchSize { get; set; }

    [TypeProperty("The number of items that can fail before the run fails, or -1 for no limit.")]
    public int? MaxFailedItems { get; set; }

    [TypeProperty("The number of items in a batch that can fail before the run fails, or -1 for no limit.")]
    public int? MaxFailedItemsPerBatch { get; set; }

    [TypeProperty("Data source specific configuration.")]
    public IndexingConfiguration? Configuration { get; set; }
}

public enum IndexerParsingMode
{
    @default,
    text,
    delimitedText,
    json,
    jsonArray,
    jsonLines,
    markdown,
}

public enum IndexerDataToExtract
{
    storageMetadata,
    allMetadata,
    contentAndMetadata,
}

public enum IndexerImageAction
{
    none,
    generateNormalizedImages,
    generateNormalizedImagePerPage,
}

public enum IndexerExecutionEnvironment
{
    standard,
    @private,
}

public class IndexingConfiguration
{
    [TypeProperty("How blob content is parsed.")]
    public IndexerParsingMode? ParsingMode { get; set; }

    [TypeProperty("What to extract from blobs.")]
    public IndexerDataToExtract? DataToExtract { get; set; }

    [TypeProperty("How embedded images are processed.")]
    public IndexerImageAction? ImageAction { get; set; }

    [TypeProperty("A comma-separated list of file extensions to index, e.g. '.pdf,.docx'.")]
    public string? IndexedFileNameExtensions { get; set; }

    [TypeProperty("A comma-separated list of file extensions to skip, e.g. '.png,.jpg'.")]
    public string? ExcludedFileNameExtensions { get; set; }

    [TypeProperty("Whether to fail when a blob's content type isn't supported, rather than skip it.")]
    public bool? FailOnUnsupportedContentType { get; set; }

    [TypeProperty("Whether to fail when a document can't be parsed, rather than skip it.")]
    public bool? FailOnUnprocessableDocument { get; set; }

    [TypeProperty("Whether to index only the storage metadata of blobs that are too large to process.")]
    public bool? IndexStorageMetadataOnlyForOversizedDocuments { get; set; }

    [TypeProperty("Whether the first line of each 'delimitedText' blob holds the column headers.")]
    public bool? FirstLineContainsHeaders { get; set; }

    [TypeProperty("The delimiter for 'delimitedText' blobs.")]
    public string? DelimitedTextDelimiter { get; set; }

    [TypeProperty("A comma-separated list of column headers for 'delimitedText' blobs.")]
    public string? DelimitedTextHeaders { get; set; }

    [TypeProperty("A JSON path to the documents within 'jsonArray' blobs.")]
    public string? DocumentRoot { get; set; }

    [TypeProperty("Whether skills can read the original file data through '/document/file_data'.")]
    public bool? AllowSkillsetToReadFileData { get; set; }

    [TypeProperty("The timeout for SQL queries, as a 'hh:mm:ss' string.")]
    public string? QueryTimeout { get; set; }

    [TypeProperty("Where the indexer runs. Use 'private' to reach private endpoints.")]
    public IndexerExecutionEnvironment? ExecutionEnvironment { get; set; }
}

public class FieldMapping
{
    [TypeProperty("The name of the source field, or the path of a skillset output.", ObjectTypePropertyFlags.Required)]
    public required string SourceFieldName { get; set; }

    [TypeProperty("The name of the index field. Defaults to the source field name.")]
    public string? TargetFieldName { get; set; }

    [TypeProperty("A function applied to the value before it is indexed.")]
    public FieldMappingFunction? MappingFunction { get; set; }
}

public enum FieldMappingFunctionName
{
    base64Encode,
    base64Decode,
    extractTokenAtPosition,
    jsonArrayToStringCollection,
    urlEncode,
    urlDecode,
}

public class FieldMappingFunction
{
    [TypeProperty("The mapping function.", ObjectTypePropertyFlags.Required)]
    public FieldMappingFunctionName Name { get; set; }

    [TypeProperty("For 'base64Encode': whether to use URL-safe encoding.")]
    public bool? UseHttpServerUtilityUrlTokenEncode { get; set; }

    [TypeProperty("For 'base64Decode': whether to use URL-safe decoding.")]
    public bool? UseHttpServerUtilityUrlTokenDecode { get; set; }

    [TypeProperty("For 'extractTokenAtPosition': the token delimiter.")]
    public string? Delimiter { get; set; }

    [TypeProperty("For 'extractTokenAtPosition': the zero-based token position.")]
    public int? Position { get; set; }
}
