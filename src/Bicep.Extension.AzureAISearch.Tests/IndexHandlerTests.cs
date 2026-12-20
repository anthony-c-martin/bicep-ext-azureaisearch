using System.Net;
using System.Text.Json.Nodes;
using Bicep.Extension.AzureAISearch.Handlers;

namespace Bicep.Extension.AzureAISearch.Tests;

[TestClass]
public class IndexHandlerTests
{
    private readonly FakeSearchService service = new();
    private IndexHandler handler = null!;

    [TestInitialize]
    public void Initialize() => handler = new IndexHandler(HandlerHarness.ClientFactory(service));

    private static object Hotels(params object[] extraFields) => new
    {
        name = "hotels",
        fields = new object[]
        {
            new { name = "id", type = "Edm.String", key = true, filterable = true },
            new { name = "title", type = "Edm.String", searchable = true, analyzer = "en.microsoft" },
            new
            {
                name = "address",
                type = "Edm.ComplexType",
                fields = new object[] { new { name = "city", type = "Edm.String", filterable = true } },
            },
            new
            {
                name = "embedding",
                type = "Collection(Edm.Single)",
                searchable = true,
                dimensions = 1536,
                vectorSearchProfile = "default",
            },
        }.Concat(extraFields).ToArray(),
        suggesters = new[] { new { name = "sg", sourceFields = new[] { "title" } } },
        vectorSearch = new
        {
            algorithms = new[] { new { name = "hnsw", kind = "hnsw", hnswParameters = new { metric = "cosine" } } },
            profiles = new[] { new { name = "default", algorithm = "hnsw", vectorizer = "aoai" } },
            vectorizers = new[]
            {
                new
                {
                    name = "aoai",
                    kind = "azureOpenAI",
                    azureOpenAIParameters = new
                    {
                        resourceUri = "https://aoai.openai.azure.com",
                        deploymentId = "embedding",
                        modelName = "text-embedding-3-small",
                        apiKey = "secret",
                    },
                },
            },
        },
    };

    [TestMethod]
    public async Task CreateOrUpdate_SendsTheRestShapeAndRedactsSecrets()
    {
        var response = await handler.CreateOrUpdateAsync(Hotels());

        var sent = service.Sent(HttpMethod.Put, "indexes/hotels").Single();
        Assert.AreEqual("analyzingInfixMatching", sent["suggesters"]![0]!["searchMode"]!.GetValue<string>());
        Assert.AreEqual("city", sent["fields"]![2]!["fields"]![0]!["name"]!.GetValue<string>());
        Assert.AreEqual(1536, sent["fields"]![3]!["dimensions"]!.GetValue<int>());
        Assert.AreEqual("secret", sent["vectorSearch"]!["vectorizers"]![0]!["azureOpenAIParameters"]!["apiKey"]!.GetValue<string>());

        var properties = response.ResourceProperties();
        Assert.IsFalse(properties.GetProperty("vectorSearch").GetProperty("vectorizers")[0].GetProperty("azureOpenAIParameters").TryGetProperty("apiKey", out _));
        Assert.IsFalse(string.IsNullOrEmpty(properties.GetProperty("eTag").GetString()));
    }

    [TestMethod]
    public async Task CreateOrUpdate_AllowsAdditiveChanges()
    {
        await handler.CreateOrUpdateAsync(Hotels());

        var response = await handler.CreateOrUpdateAsync(Hotels(new { name = "rating", type = "Edm.Int32", filterable = true }));

        response.ResourceProperties();
        Assert.AreEqual(2, service.Sent(HttpMethod.Put, "indexes/hotels").Count());
    }

    [TestMethod]
    public async Task CreateOrUpdate_RejectsIncompatibleChangesWithoutCallingTheService()
    {
        await handler.CreateOrUpdateAsync(Hotels());
        var existing = (JsonObject)service.Resources["indexes/hotels"].DeepClone();
        existing["fields"]!.AsArray().Add(new JsonObject { ["name"] = "legacy", ["type"] = "Edm.String" });
        existing["fields"]![1]!["analyzer"] = "standard.lucene";
        existing["fields"]![2]!["fields"]![0]!["filterable"] = false;
        service.Resources["indexes/hotels"] = existing;

        var response = await handler.CreateOrUpdateAsync(Hotels());

        Assert.AreEqual("IncompatibleIndexChange", response.ErrorCode());
        StringAssert.Contains(response.ErrorMessage(), "legacy");
        StringAssert.Contains(response.ErrorMessage(), "title");
        StringAssert.Contains(response.ErrorMessage(), "address/city");
        Assert.AreEqual(1, service.Sent(HttpMethod.Put, "indexes/hotels").Count());
    }

    [TestMethod]
    public async Task CreateOrUpdate_RequiresASingleStringKey()
    {
        var response = await handler.CreateOrUpdateAsync(new
        {
            name = "bad",
            fields = new[] { new { name = "id", type = "Edm.Int32", key = true } },
        });

        Assert.AreEqual("InvalidKeyField", response.ErrorCode());
        Assert.IsEmpty(service.Requests);
    }

    [TestMethod]
    public async Task Get_ReturnsTheBicepShape()
    {
        await handler.CreateOrUpdateAsync(Hotels());

        var properties = (await handler.GetAsync("hotels")).ResourceProperties();

        Assert.AreEqual("hotels", properties.GetProperty("name").GetString());
        Assert.IsFalse(properties.GetProperty("suggesters")[0].TryGetProperty("searchMode", out _));
        Assert.AreEqual("city", properties.GetProperty("fields")[2].GetProperty("fields")[0].GetProperty("name").GetString());
        Assert.IsFalse(string.IsNullOrEmpty(properties.GetProperty("eTag").GetString()));
    }

    [TestMethod]
    public async Task Get_ReportsMissingIndexes()
        => Assert.AreEqual("ResourceNotFound", (await handler.GetAsync("missing")).ErrorCode());

    [TestMethod]
    public async Task Delete_IsIdempotent()
    {
        await handler.CreateOrUpdateAsync(Hotels());

        Assert.IsNull((await handler.DeleteAsync("hotels")).ErrorData);
        Assert.IsNull((await handler.DeleteAsync("hotels")).ErrorData);
        Assert.IsEmpty(service.Resources);
    }

    [TestMethod]
    public async Task ServiceErrors_UseTheServiceMessage()
    {
        service.Override = _ => FakeSearchService.Error(HttpStatusCode.Forbidden, "Authorization failed.");

        var response = await handler.CreateOrUpdateAsync(Hotels());

        Assert.AreEqual("SearchApiError403", response.ErrorCode());
        Assert.AreEqual("Authorization failed. (HTTP 403)", response.ErrorMessage());
    }
}
