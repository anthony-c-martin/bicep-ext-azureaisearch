using System.Text.Json;
using Bicep.Extension.AzureAISearch.Models;
using Bicep.Local.Extension.Builder.Models;
using Bicep.Local.Extension.Types;
using Bicep.Local.Extension.Types.Models;

namespace Bicep.Extension.AzureAISearch.Tests;

/// <summary>
/// The Bicep type definition is built by reflection at startup, so unsupported property types only
/// surface at runtime. Generating it here keeps that failure at build time instead.
/// </summary>
[TestClass]
public class TypeDefinitionTests
{
    private static readonly string[] ExpectedResourceTypes =
    [
        "Alias",
        "DataSource",
        "Index",
        "Indexer",
        "Skillset",
        "SynonymMap",
    ];

    private static TypeDefinition GenerateTypeDefinition()
        => new TypeDefinitionBuilder(
            new ExtensionInfo("azureaisearch", "0.0.1-test", isSingleton: true),
            new TypeProvider(
                [typeof(Configuration).Assembly],
                new ConfigurationTypeContainer(typeof(Configuration))))
            .GenerateTypeDefinition();

    private static JsonElement[] Types()
        => [.. JsonSerializer.Deserialize<JsonElement>(GenerateTypeDefinition().TypeFileContents["types.json"]).EnumerateArray()];

    private static JsonElement ObjectType(JsonElement[] types, string name)
        => types.Single(type => type.GetProperty("$type").GetString() == "ObjectType"
            && type.GetProperty("name").GetString() == name);

    private static JsonElement Resolve(JsonElement[] types, JsonElement property)
        => types[int.Parse(property.GetProperty("type").GetProperty("$ref").GetString()!.Split('/')[^1])];

    [TestMethod]
    public void TypeDefinition_ExposesEveryResourceType()
    {
        var index = JsonSerializer.Deserialize<JsonElement>(GenerateTypeDefinition().IndexFileContent);

        var resourceTypes = index.GetProperty("resources").EnumerateObject().Select(x => x.Name).Order().ToArray();

        CollectionAssert.AreEqual(ExpectedResourceTypes, resourceTypes);
    }

    [TestMethod]
    [DataRow(nameof(Configuration), "apiKey")]
    [DataRow(nameof(Configuration), "accessToken")]
    [DataRow(nameof(DataSource), "connectionString")]
    [DataRow(nameof(Skill), "apiKey")]
    [DataRow(nameof(SkillsetAIServices), "key")]
    [DataRow(nameof(AzureOpenAIVectorizerParameters), "apiKey")]
    public void TypeDefinition_MarksSecretsAsSecure(string typeName, string propertyName)
    {
        var types = Types();
        var property = ObjectType(types, typeName).GetProperty("properties").GetProperty(propertyName);

        Assert.IsTrue(
            Resolve(types, property).TryGetProperty("sensitive", out var sensitive) && sensitive.GetBoolean(),
            $"'{typeName}.{propertyName}' should be declared as a secure string.");
    }

    [TestMethod]
    public void TypeDefinition_UsesRestCasingForEnumLiterals()
    {
        var literals = Types()
            .Where(type => type.GetProperty("$type").GetString() == "StringLiteralType")
            .Select(type => type.GetProperty("value").GetString())
            .ToHashSet(StringComparer.Ordinal);

        foreach (var expected in new[] { "hnsw", "azureblob", "base64Encode", "SplitSkill", "skipIndexingParentDocuments" })
        {
            Assert.Contains(expected, literals);
        }
    }
}
