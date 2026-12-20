using System.Text.Json.Nodes;
using Azure.Search.Documents.Indexes.Models;

namespace Bicep.Extension.AzureAISearch.Handlers;

public sealed class SkillsetHandler(SearchClientFactory clientFactory)
    : SearchResourceHandler<Skillset, SkillsetIdentifiers, SearchIndexerSkillset>(clientFactory)
{
    private const string AIServicesByKeyType = "#Microsoft.Azure.Search.AIServicesByKey";
    private const string AIServicesByIdentityType = "#Microsoft.Azure.Search.AIServicesByIdentity";

    internal static readonly IReadOnlyDictionary<SkillType, string> SkillTypes = new Dictionary<SkillType, string>
    {
        [SkillType.AzureOpenAIEmbeddingSkill] = "#Microsoft.Skills.Text.AzureOpenAIEmbeddingSkill",
        [SkillType.DocumentExtractionSkill] = "#Microsoft.Skills.Util.DocumentExtractionSkill",
        [SkillType.DocumentIntelligenceLayoutSkill] = "#Microsoft.Skills.Util.DocumentIntelligenceLayoutSkill",
        [SkillType.EntityRecognitionSkill] = "#Microsoft.Skills.Text.V3.EntityRecognitionSkill",
        [SkillType.ImageAnalysisSkill] = "#Microsoft.Skills.Vision.ImageAnalysisSkill",
        [SkillType.KeyPhraseExtractionSkill] = "#Microsoft.Skills.Text.KeyPhraseExtractionSkill",
        [SkillType.LanguageDetectionSkill] = "#Microsoft.Skills.Text.LanguageDetectionSkill",
        [SkillType.MergeSkill] = "#Microsoft.Skills.Text.MergeSkill",
        [SkillType.OcrSkill] = "#Microsoft.Skills.Vision.OcrSkill",
        [SkillType.ShaperSkill] = "#Microsoft.Skills.Util.ShaperSkill",
        [SkillType.SplitSkill] = "#Microsoft.Skills.Text.SplitSkill",
        [SkillType.TranslationSkill] = "#Microsoft.Skills.Text.TranslationSkill",
        [SkillType.WebApiSkill] = "#Microsoft.Skills.Custom.WebApiSkill",
    };

    protected override string ResourceKind => "skillset";

    protected override SkillsetIdentifiers GetIdentifiers(Skillset properties) => new() { Name = properties.Name };

    protected override async Task<SearchIndexerSkillset> GetAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexerClient(configuration).GetSkillsetAsync(name, cancellationToken);

    protected override async Task<SearchIndexerSkillset> PutAsync(Configuration configuration, SearchIndexerSkillset model, CancellationToken cancellationToken)
        => model.ETag is null
            ? await ClientFactory.CreateIndexerClient(configuration).CreateSkillsetAsync(model, cancellationToken)
            : await ClientFactory.CreateIndexerClient(configuration).CreateOrUpdateSkillsetAsync(model, onlyIfUnchanged: true, cancellationToken);

    protected override async Task DeleteAsync(Configuration configuration, string name, CancellationToken cancellationToken)
        => await ClientFactory.CreateIndexerClient(configuration).DeleteSkillsetAsync(name, cancellationToken);

    protected override void ToRest(JsonObject node)
    {
        foreach (var skill in SearchJson.Objects(node["skills"]))
        {
            SearchJson.ToODataType(skill, SkillTypes);
        }

        if (node["aiServices"] is JsonObject aiServices)
        {
            node["cognitiveServices"] = new JsonObject
            {
                [SearchJson.ODataType] = aiServices["key"] is null ? AIServicesByIdentityType : AIServicesByKeyType,
                ["subdomainUrl"] = aiServices["subdomainUrl"]?.DeepClone(),
                ["key"] = aiServices["key"]?.DeepClone(),
            };
            SearchJson.RemoveNulls(node["cognitiveServices"]);
            node.Remove("aiServices");
        }
    }

    protected override void FromRest(JsonObject node)
    {
        foreach (var skill in SearchJson.Objects(node["skills"]))
        {
            SearchJson.FromODataType(skill, SkillTypes, "skill");
        }

        if (node["cognitiveServices"] is JsonObject cognitiveServices
            && cognitiveServices[SearchJson.ODataType]?.GetValue<string>() is AIServicesByKeyType or AIServicesByIdentityType)
        {
            cognitiveServices.Remove(SearchJson.ODataType);
            cognitiveServices.Remove("key");
            node["aiServices"] = cognitiveServices.DeepClone();
            node.Remove("cognitiveServices");
        }
        else if (node["cognitiveServices"]?[SearchJson.ODataType]?.GetValue<string>() == "#Microsoft.Azure.Search.DefaultCognitiveServices")
        {
            node.Remove("cognitiveServices");
        }
    }

    protected override void Redact(Skillset properties)
    {
        foreach (var skill in properties.Skills)
        {
            skill.ApiKey = null;
            skill.HttpHeaders = null;
        }

        properties.AiServices?.Key = null;
    }
}
