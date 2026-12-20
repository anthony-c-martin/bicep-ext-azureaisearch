using System.Text.Json.Nodes;
using Bicep.Extension.AzureAISearch.Handlers;

namespace Bicep.Extension.AzureAISearch.Tests;

[TestClass]
public class ResourceHandlerTests
{
    private readonly FakeSearchService service = new();

    private SearchClientFactory Factory => HandlerHarness.ClientFactory(service);

    [TestMethod]
    public async Task SynonymMap_JoinsRulesAndSplitsThemOnRead()
    {
        var handler = new SynonymMapHandler(Factory);

        await handler.CreateOrUpdateAsync(new { name = "syn", synonyms = new[] { "usa, united states", "uk => united kingdom" } });

        var sent = service.Sent(HttpMethod.Put, "synonymmaps/syn").Single();
        Assert.AreEqual("solr", sent["format"]!.GetValue<string>());
        Assert.AreEqual("usa, united states\nuk => united kingdom", sent["synonyms"]!.GetValue<string>());

        var synonyms = (await handler.GetAsync("syn")).ResourceProperties().GetProperty("synonyms");
        Assert.AreEqual(2, synonyms.GetArrayLength());
        Assert.AreEqual("uk => united kingdom", synonyms[1].GetString());
    }

    [TestMethod]
    public async Task SynonymMap_RejectsMultiLineRules()
    {
        var response = await new SynonymMapHandler(Factory).PreviewAsync(new { name = "syn", synonyms = new[] { "a, b\nc, d" } });

        Assert.AreEqual("InvalidSynonymRule", response.ErrorCode());
    }

    [TestMethod]
    public async Task Alias_RequiresExactlyOneIndex()
    {
        var response = await new AliasHandler(Factory).PreviewAsync(new { name = "a", indexes = new[] { "x", "y" } });

        Assert.AreEqual("InvalidAliasIndexes", response.ErrorCode());
    }

    [TestMethod]
    public async Task DataSource_MapsCredentialsIdentityAndPolicies()
    {
        var handler = new DataSourceHandler(Factory);

        var response = await handler.CreateOrUpdateAsync(new
        {
            name = "docs",
            type = "azureblob",
            connectionString = "ResourceId=/subscriptions/x/resourceGroups/y/providers/Microsoft.Storage/storageAccounts/z;",
            container = new { name = "documents" },
            userAssignedIdentity = "/subscriptions/x/resourceGroups/y/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id",
            dataDeletionDetectionPolicy = new { type = "NativeBlobSoftDelete" },
        });

        Assert.IsFalse(response.ResourceProperties().TryGetProperty("connectionString", out _));

        var sent = service.Sent(HttpMethod.Put, "datasources/docs").Single();
        StringAssert.StartsWith(sent["credentials"]!["connectionString"]!.GetValue<string>(), "ResourceId=");
        Assert.IsNull(sent["connectionString"]);
        Assert.AreEqual("#Microsoft.Azure.Search.DataUserAssignedIdentity", sent["identity"]!["@odata.type"]!.GetValue<string>());
        Assert.AreEqual("#Microsoft.Azure.Search.NativeBlobSoftDeleteDeletionDetectionPolicy", sent["dataDeletionDetectionPolicy"]!["@odata.type"]!.GetValue<string>());

        var properties = (await handler.GetAsync("docs")).ResourceProperties();
        Assert.IsFalse(properties.TryGetProperty("connectionString", out _));
        Assert.IsFalse(properties.TryGetProperty("credentials", out _));
        Assert.AreEqual("NativeBlobSoftDelete", properties.GetProperty("dataDeletionDetectionPolicy").GetProperty("type").GetString());
        StringAssert.EndsWith(properties.GetProperty("userAssignedIdentity").GetString(), "/userAssignedIdentities/id");
    }

    [TestMethod]
    public async Task DataSource_RequiresAConnectionString()
    {
        var response = await new DataSourceHandler(Factory).PreviewAsync(new { name = "docs", type = "azureblob", container = new { name = "c" } });

        Assert.AreEqual("MissingConnectionString", response.ErrorCode());
    }

    [TestMethod]
    public async Task Indexer_NestsMappingFunctionParameters()
    {
        var handler = new IndexerHandler(Factory);

        await handler.CreateOrUpdateAsync(new
        {
            name = "docs-indexer",
            dataSourceName = "docs",
            targetIndexName = "docs",
            schedule = new { interval = "PT1H" },
            fieldMappings = new[]
            {
                new
                {
                    sourceFieldName = "metadata_storage_path",
                    targetFieldName = "id",
                    mappingFunction = new { name = "base64Encode", useHttpServerUtilityUrlTokenEncode = false },
                },
            },
        });

        var function = service.Sent(HttpMethod.Put, "indexers/docs-indexer").Single()["fieldMappings"]![0]!["mappingFunction"]!;
        Assert.IsFalse(function["parameters"]!["useHttpServerUtilityUrlTokenEncode"]!.GetValue<bool>());
        Assert.IsNull(function["useHttpServerUtilityUrlTokenEncode"]);

        var read = (await handler.GetAsync("docs-indexer")).ResourceProperties().GetProperty("fieldMappings")[0].GetProperty("mappingFunction");
        Assert.IsFalse(read.GetProperty("useHttpServerUtilityUrlTokenEncode").GetBoolean());
        Assert.IsFalse(read.TryGetProperty("parameters", out _));
    }

    [TestMethod]
    public void Skillset_MapsEverySkillTypeToAKnownSdkType()
    {
        var handler = new SkillsetHandler(Factory);

        foreach (var type in Enum.GetValues<SkillType>())
        {
            var (_, model) = handler.BuildModel(new Skillset
            {
                Name = "s",
                Skills = [new Skill { Type = type, Inputs = [new() { Name = "text", Source = "/document/content" }] }],
            });

            Assert.IsFalse(
                model.Skills.Single().GetType().Name.StartsWith("Unknown", StringComparison.Ordinal),
                $"'{type}' was not recognised by the SDK.");
        }
    }

    [TestMethod]
    public async Task Skillset_MapsAIServicesAndRedactsKeys()
    {
        var handler = new SkillsetHandler(Factory);

        var response = await handler.CreateOrUpdateAsync(new
        {
            name = "enrich",
            aiServices = new { subdomainUrl = "https://ais.cognitiveservices.azure.com", key = "secret" },
            skills = new[]
            {
                new
                {
                    type = "AzureOpenAIEmbeddingSkill",
                    context = "/document/pages/*",
                    resourceUri = "https://aoai.openai.azure.com",
                    deploymentId = "embedding",
                    modelName = "text-embedding-3-small",
                    apiKey = "aoai-secret",
                    inputs = new[] { new { name = "text", source = "/document/pages/*" } },
                    outputs = new[] { new { name = "embedding", targetName = "vector" } },
                },
            },
        });

        var properties = response.ResourceProperties();
        Assert.IsFalse(properties.GetProperty("aiServices").TryGetProperty("key", out _));
        Assert.IsFalse(properties.GetProperty("skills")[0].TryGetProperty("apiKey", out _));

        var sent = service.Sent(HttpMethod.Put, "skillsets/enrich").Single();
        Assert.AreEqual("#Microsoft.Azure.Search.AIServicesByKey", sent["cognitiveServices"]!["@odata.type"]!.GetValue<string>());
        Assert.AreEqual("#Microsoft.Skills.Text.AzureOpenAIEmbeddingSkill", sent["skills"]![0]!["@odata.type"]!.GetValue<string>());

        var read = (await handler.GetAsync("enrich")).ResourceProperties();
        Assert.AreEqual("AzureOpenAIEmbeddingSkill", read.GetProperty("skills")[0].GetProperty("type").GetString());
        Assert.AreEqual("https://ais.cognitiveservices.azure.com", read.GetProperty("aiServices").GetProperty("subdomainUrl").GetString());
        Assert.IsFalse(read.TryGetProperty("cognitiveServices", out _));
    }

    [TestMethod]
    public async Task Skillset_RejectsUnmodelledSkillsOnRead()
    {
        service.Put("skillsets", new JsonObject
        {
            ["name"] = "legacy",
            ["skills"] = new JsonArray(new JsonObject
            {
                ["@odata.type"] = "#Microsoft.Skills.Text.SentimentSkill",
                ["inputs"] = new JsonArray(),
                ["outputs"] = new JsonArray(),
            }),
        });

        var response = await new SkillsetHandler(Factory).GetAsync("legacy");

        Assert.AreEqual("UnsupportedDefinition", response.ErrorCode());
    }
}
