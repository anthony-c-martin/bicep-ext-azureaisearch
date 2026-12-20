using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Bicep.Extension.AzureAISearch.Tests;

/// <summary>
/// An in-memory stand-in for the search service REST API, so handlers can be exercised end to end
/// through the Azure SDK without a real service.
/// </summary>
public sealed partial class FakeSearchService : HttpMessageHandler
{
    private int etag;

    public Dictionary<string, JsonObject> Resources { get; } = new(StringComparer.Ordinal);

    public List<(HttpMethod Method, string Path, JsonObject? Body)> Requests { get; } = [];

    /// <summary>Lets a test replace the response for a request; return null to fall through.</summary>
    public Func<HttpRequestMessage, HttpResponseMessage?>? Override { get; set; }

    public JsonObject Put(string collection, JsonObject body)
    {
        var stored = (JsonObject)body.DeepClone();
        stored["@odata.etag"] = $"\"0x{++etag:X}\"";
        Resources[$"{collection}/{stored["name"]!.GetValue<string>()}"] = stored;
        return stored;
    }

    public IEnumerable<JsonObject> Sent(HttpMethod method, string collection)
        => Requests.Where(r => r.Method == method && r.Path.StartsWith(collection, StringComparison.Ordinal) && r.Body is not null)
            .Select(r => r.Body!);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? null
            : JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken)) as JsonObject;

        var match = ResourcePath().Match(request.RequestUri!.AbsolutePath);
        var collection = match.Groups["collection"].Value;
        var name = Uri.UnescapeDataString(match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["plain"].Value);
        var key = request.Method == HttpMethod.Post ? $"{collection}/{body!["name"]}" : $"{collection}/{name}";

        Requests.Add((request.Method, key, body));

        if (Override?.Invoke(request) is { } overridden)
        {
            return overridden;
        }

        if (!match.Success)
        {
            return Error(HttpStatusCode.BadRequest, $"Unexpected path '{request.RequestUri.AbsolutePath}'.");
        }

        if (request.Method == HttpMethod.Post)
        {
            return Resources.ContainsKey(key)
                ? Error(HttpStatusCode.Conflict, "Already exists.")
                : Json(HttpStatusCode.Created, Read(collection, Put(collection, body!)));
        }

        if (request.Method == HttpMethod.Put)
        {
            if (!Resources.TryGetValue(key, out var current) ||
                request.Headers.IfMatch.ToString() != current["@odata.etag"]!.GetValue<string>())
            {
                return Error(HttpStatusCode.PreconditionFailed, "Definition changed.");
            }

            var stored = Put(collection, body!);
            return Json(HttpStatusCode.OK, Read(collection, stored));
        }

        if (!Resources.TryGetValue(key, out var resource))
        {
            return Error(HttpStatusCode.NotFound, $"No {collection} with the name '{name}' was found in the service.");
        }

        if (request.Method == HttpMethod.Get)
        {
            return Json(HttpStatusCode.OK, Read(collection, resource));
        }

        if (request.Method == HttpMethod.Delete)
        {
            Resources.Remove(key);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return Error(HttpStatusCode.MethodNotAllowed, "Unsupported method.");
    }

    public static HttpResponseMessage Error(HttpStatusCode status, string message, string code = "")
        => Json(status, new JsonObject { ["error"] = new JsonObject { ["code"] = code, ["message"] = message } });

    private static HttpResponseMessage Json(HttpStatusCode status, JsonObject body)
        => new(status) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };

    // Like the real service, never return data source credentials.
    private static JsonObject Read(string collection, JsonObject stored)
    {
        var copy = (JsonObject)stored.DeepClone();
        if (collection == "datasources")
        {
            copy["credentials"] = new JsonObject { ["connectionString"] = null };
        }

        return copy;
    }

    [GeneratedRegex(@"^/(?<collection>indexes|synonymmaps|datasources|indexers|skillsets|aliases)(?:\('(?<quoted>[^']*)'\)|/(?<plain>[^/]+))?$")]
    private static partial Regex ResourcePath();
}
