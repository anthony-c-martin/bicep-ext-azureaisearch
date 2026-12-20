using Bicep.Extension.AzureAISearch.Handlers;

namespace Bicep.Extension.AzureAISearch.Tests;

[TestClass]
public class ConfigurationTests
{
    [TestMethod]
    public void Audience_FollowsServiceCloudUnlessOverridden()
    {
        var factory = new SearchClientFactory();
        var config = new Configuration { ServiceName = "svc", EndpointSuffix = "search.azure.us" };
        var endpoint = SearchClientFactory.Validate(config);
        Assert.AreEqual(Azure.Search.Documents.SearchAudience.AzureGovernment, factory.Options(config, endpoint).Audience);
        config.Audience = "https://search.example.org";
        Assert.AreEqual(config.Audience, factory.Options(config, endpoint).Audience.ToString());
    }

    [TestMethod]
    public void Validate_DerivesTheEndpointFromTheServiceName()
    {
        Assert.AreEqual(
            new Uri("https://my-search.search.windows.net"),
            SearchClientFactory.Validate(new Configuration { ServiceName = "my-search" }));

        Assert.AreEqual(
            new Uri("https://my-search.search.azure.us"),
            SearchClientFactory.Validate(new Configuration { ServiceName = "my-search", EndpointSuffix = ".search.azure.us" }));
    }

    [TestMethod]
    public void Validate_AcceptsAnExplicitEndpoint()
        => Assert.AreEqual(
            new Uri("https://custom.example.com"),
            SearchClientFactory.Validate(new Configuration { Endpoint = "https://custom.example.com", ApiKey = "key" }));

    [TestMethod]
    [DataRow(null, null, null, null, null, "Either 'serviceName' or 'endpoint'")]
    [DataRow("svc", "https://svc.search.windows.net", null, null, null, "Only one of 'endpoint' or 'serviceName'")]
    [DataRow(null, "not a uri", null, null, null, "not a valid absolute")]
    [DataRow("svc", null, "key", "token", null, "Only one of 'apiKey' or 'accessToken'")]
    [DataRow("svc", null, "key", null, true, "cannot be combined")]
    [DataRow("svc", null, null, null, false, "No credential was supplied")]
    public void Validate_RejectsInvalidConfiguration(
        string? serviceName, string? endpoint, string? apiKey, string? accessToken, bool? useDefaultAzureCredential, string expected)
    {
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => SearchClientFactory.Validate(new Configuration
        {
            ServiceName = serviceName,
            Endpoint = endpoint,
            ApiKey = apiKey,
            AccessToken = accessToken,
            UseDefaultAzureCredential = useDefaultAzureCredential,
        }));

        Assert.Contains(expected, exception.Message);
    }

    [TestMethod]
    public async Task Handlers_ReportInvalidConfiguration()
    {
        var handler = new AliasHandler(HandlerHarness.ClientFactory(new FakeSearchService()));

        var response = await handler.PreviewAsync(new { name = "a", indexes = new[] { "i" } }, config: new { apiKey = "key" });

        Assert.AreEqual("InvalidConfiguration", response.ErrorCode());
    }
}
