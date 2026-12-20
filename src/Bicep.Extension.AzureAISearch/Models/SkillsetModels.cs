using Azure.Bicep.Types.Concrete;
using Bicep.Local.Extension.Types.Attributes;

namespace Bicep.Extension.AzureAISearch.Models;

public class SkillsetIdentifiers : ISearchResourceIdentifiers
{
    [TypeProperty("The name of the skillset.", ObjectTypePropertyFlags.Identifier | ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }
}

[ResourceType("Skillset")]
public class Skillset : SkillsetIdentifiers, ISearchResource
{
    [TypeProperty("The skills that enrich each document.", ObjectTypePropertyFlags.Required)]
    public List<Skill> Skills { get; set; } = [];

    [TypeProperty("A description of the skillset.")]
    public string? Description { get; set; }

    [TypeProperty("The Azure AI services resource billed for skills that need one.")]
    public SkillsetAIServices? AiServices { get; set; }

    [TypeProperty("Projections of enriched content into secondary indexes, e.g. one document per chunk.")]
    public IndexProjections? IndexProjections { get; set; }

    [TypeProperty("The ETag of the skillset.", ObjectTypePropertyFlags.ReadOnly)]
    public string? ETag { get; set; }
}

public class SkillsetAIServices
{
    [TypeProperty("The Azure AI services endpoint, e.g. 'https://my-ai.cognitiveservices.azure.com'.", ObjectTypePropertyFlags.Required)]
    public required string SubdomainUrl { get; set; }

    [TypeProperty("An Azure AI services key. Omit to use the search service's managed identity.", ObjectTypePropertyFlags.WriteOnly, isSecure: true)]
    public string? Key { get; set; }
}

public enum SkillType
{
    AzureOpenAIEmbeddingSkill,
    DocumentExtractionSkill,
    DocumentIntelligenceLayoutSkill,
    EntityRecognitionSkill,
    ImageAnalysisSkill,
    KeyPhraseExtractionSkill,
    LanguageDetectionSkill,
    MergeSkill,
    OcrSkill,
    ShaperSkill,
    SplitSkill,
    TranslationSkill,
    WebApiSkill,
}

public enum TextSplitMode
{
    pages,
    sentences,
}

public enum SplitSkillUnit
{
    characters,
    azureOpenAITokens,
}

public enum OcrLineEnding
{
    space,
    carriageReturn,
    lineFeed,
    carriageReturnLineFeed,
}

/// <summary>
/// A skill. The Bicep type system has no discriminated unions, so every skill shares one shape:
/// set the properties that apply to the chosen 'type'.
/// </summary>
public class Skill
{
    [TypeProperty("The skill type.", ObjectTypePropertyFlags.Required)]
    public SkillType Type { get; set; }

    [TypeProperty("The name of the skill, unique within the skillset.")]
    public string? Name { get; set; }

    [TypeProperty("A description of the skill.")]
    public string? Description { get; set; }

    [TypeProperty("The level at which the skill runs, e.g. '/document' or '/document/pages/*'.")]
    public string? Context { get; set; }

    [TypeProperty("The inputs of the skill.", ObjectTypePropertyFlags.Required)]
    public List<SkillInput> Inputs { get; set; } = [];

    [TypeProperty("The outputs of the skill.", ObjectTypePropertyFlags.Required)]
    public List<SkillOutput> Outputs { get; set; } = [];

    [TypeProperty("Split, Ocr, KeyPhraseExtraction, EntityRecognition, ImageAnalysis: the default language code, e.g. 'en'.")]
    public string? DefaultLanguageCode { get; set; }

    [TypeProperty("Split: whether to split into pages or sentences.")]
    public TextSplitMode? TextSplitMode { get; set; }

    [TypeProperty("Split: the maximum length of each page, in 'unit's.")]
    public int? MaximumPageLength { get; set; }

    [TypeProperty("Split: the overlap between consecutive pages, in 'unit's.")]
    public int? PageOverlapLength { get; set; }

    [TypeProperty("Split: the maximum number of pages to produce.")]
    public int? MaximumPagesToTake { get; set; }

    [TypeProperty("Split: the unit page lengths are measured in.")]
    public SplitSkillUnit? Unit { get; set; }

    [TypeProperty("AzureOpenAIEmbedding: the Azure OpenAI resource URI.")]
    public string? ResourceUri { get; set; }

    [TypeProperty("AzureOpenAIEmbedding: the embedding model deployment name.")]
    public string? DeploymentId { get; set; }

    [TypeProperty("AzureOpenAIEmbedding: the embedding model name, e.g. 'text-embedding-3-small'.")]
    public string? ModelName { get; set; }

    [TypeProperty("AzureOpenAIEmbedding: the number of dimensions to produce.")]
    public int? Dimensions { get; set; }

    [TypeProperty("AzureOpenAIEmbedding: an Azure OpenAI API key. Omit to use the search service's managed identity.", ObjectTypePropertyFlags.WriteOnly, isSecure: true)]
    public string? ApiKey { get; set; }

    [TypeProperty("Ocr: whether to detect text orientation.")]
    public bool? DetectOrientation { get; set; }

    [TypeProperty("Ocr: the line separator.")]
    public OcrLineEnding? LineEnding { get; set; }

    [TypeProperty("Merge: the tag inserted before merged text.")]
    public string? InsertPreTag { get; set; }

    [TypeProperty("Merge: the tag inserted after merged text.")]
    public string? InsertPostTag { get; set; }

    [TypeProperty("LanguageDetection: the default country hint, e.g. 'us'.")]
    public string? DefaultCountryHint { get; set; }

    [TypeProperty("LanguageDetection, KeyPhraseExtraction, EntityRecognition: the model version.")]
    public string? ModelVersion { get; set; }

    [TypeProperty("KeyPhraseExtraction: the maximum number of key phrases to return.")]
    public int? MaxKeyPhraseCount { get; set; }

    [TypeProperty("EntityRecognition: the entity categories to extract, e.g. 'Person', 'Location'.")]
    public List<string>? Categories { get; set; }

    [TypeProperty("Translation: the language to translate to, e.g. 'en'.")]
    public string? DefaultToLanguageCode { get; set; }

    [TypeProperty("Translation: the language to translate from.")]
    public string? DefaultFromLanguageCode { get; set; }

    [TypeProperty("Translation: the language to assume when detection fails.")]
    public string? SuggestedFrom { get; set; }

    [TypeProperty("ImageAnalysis: the visual features to extract, e.g. 'tags', 'description'.")]
    public List<string>? VisualFeatures { get; set; }

    [TypeProperty("ImageAnalysis: domain-specific details to extract, e.g. 'landmarks'.")]
    public List<string>? Details { get; set; }

    [TypeProperty("DocumentExtraction: the parsing mode, e.g. 'default', 'text' or 'json'.")]
    public string? ParsingMode { get; set; }

    [TypeProperty("DocumentExtraction: what to extract, e.g. 'contentAndMetadata'.")]
    public string? DataToExtract { get; set; }

    [TypeProperty("DocumentIntelligenceLayout: the output mode, e.g. 'oneToMany'.")]
    public string? OutputMode { get; set; }

    [TypeProperty("DocumentIntelligenceLayout: the output format, 'markdown' or 'text'.")]
    public string? OutputFormat { get; set; }

    [TypeProperty("DocumentIntelligenceLayout: the deepest markdown header to emit, 'h1' to 'h6'.")]
    public string? MarkdownHeaderDepth { get; set; }

    [TypeProperty("DocumentIntelligenceLayout: extra content to extract, e.g. 'images', 'locationMetadata'.")]
    public List<string>? ExtractionOptions { get; set; }

    [TypeProperty("WebApi: the URI of the Web API.")]
    public string? Uri { get; set; }

    [TypeProperty("WebApi: headers sent with each request. Prefer managed identity for authentication.", ObjectTypePropertyFlags.WriteOnly)]
    public Dictionary<string, string>? HttpHeaders { get; set; }

    [TypeProperty("WebApi: the HTTP method, e.g. 'POST'.")]
    public string? HttpMethod { get; set; }

    [TypeProperty("WebApi: the request timeout, as an ISO 8601 duration, e.g. 'PT30S'.")]
    public string? Timeout { get; set; }

    [TypeProperty("WebApi: the number of records per request.")]
    public int? BatchSize { get; set; }

    [TypeProperty("WebApi: the number of concurrent requests.")]
    public int? DegreeOfParallelism { get; set; }

    [TypeProperty("WebApi: the application ID or resource ID to request a managed identity token for.")]
    public string? AuthResourceId { get; set; }
}

public class SkillInput
{
    [TypeProperty("The name of the input.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The source of the input, e.g. '/document/content'.")]
    public string? Source { get; set; }

    [TypeProperty("The source context, for inputs built from nested 'inputs'.")]
    public string? SourceContext { get; set; }

    [TypeProperty("Nested inputs, used to build complex types with the Shaper skill.")]
    public List<SkillNestedInput>? Inputs { get; set; }
}

public class SkillNestedInput
{
    [TypeProperty("The name of the input.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The source of the input, e.g. '/document/content'.")]
    public string? Source { get; set; }

    [TypeProperty("The source context.")]
    public string? SourceContext { get; set; }
}

public class SkillOutput
{
    [TypeProperty("The name of the output.", ObjectTypePropertyFlags.Required)]
    public required string Name { get; set; }

    [TypeProperty("The name the output is stored as in the enrichment tree.")]
    public string? TargetName { get; set; }
}

public class IndexProjections
{
    [TypeProperty("The secondary indexes to project into.", ObjectTypePropertyFlags.Required)]
    public List<IndexProjectionSelector> Selectors { get; set; } = [];

    [TypeProperty("Projection parameters.")]
    public IndexProjectionParameters? Parameters { get; set; }
}

public class IndexProjectionSelector
{
    [TypeProperty("The name of the index to project into.", ObjectTypePropertyFlags.Required)]
    public required string TargetIndexName { get; set; }

    [TypeProperty("The target index field that holds the parent document key.", ObjectTypePropertyFlags.Required)]
    public required string ParentKeyFieldName { get; set; }

    [TypeProperty("The context each projected document is created from, e.g. '/document/pages/*'.", ObjectTypePropertyFlags.Required)]
    public required string SourceContext { get; set; }

    [TypeProperty("Mappings from enriched content to target index fields.", ObjectTypePropertyFlags.Required)]
    public List<SkillInput> Mappings { get; set; } = [];
}

public enum IndexProjectionMode
{
    skipIndexingParentDocuments,
    includeIndexingParentDocuments,
}

public class IndexProjectionParameters
{
    [TypeProperty("Whether parent documents are also written to the indexer's target index.")]
    public IndexProjectionMode? ProjectionMode { get; set; }
}
