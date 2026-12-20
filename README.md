# Azure AI Search Bicep Extension

This experimental local-deploy extension manages **Azure AI Search data plane** resources with Bicep:
the indexes, synonym maps, aliases, data sources, skillsets and indexers that live *inside* a search
service, rather than the service itself. Provision the service with
`Microsoft.Search/searchServices` as usual, then use this extension to define what runs in it.

It is built on the official [`Azure.Search.Documents`](https://www.nuget.org/packages/Azure.Search.Documents)
.NET SDK.

## Supported resources

| Resource type | Manages |
| --- | --- |
| `Index` | An index: fields (including complex and vector fields), suggesters, CORS, semantic ranking and vector search |
| `SynonymMap` | A Solr-format synonym map, declared as one rule per array entry |
| `Alias` | An alias pointing at an index, so queries survive index rebuilds |
| `DataSource` | A data source connection for Blob, ADLS Gen2, Table, SQL, Cosmos DB, MySQL or OneLake |
| `Skillset` | An AI enrichment skillset, with Azure AI services billing and index projections |
| `Indexer` | An indexer, with schedule, parameters and (output) field mappings |

Every resource is identified by its `name`. Bicep properties mirror the
[Search REST API](https://learn.microsoft.com/rest/api/searchservice/) property names, so the REST
documentation applies directly. The exceptions are shapes the Bicep type system can't express:

- Polymorphic objects (skills, change and deletion detection policies) use a `type` enum in place of
  the REST `@odata.type`, e.g. `type: 'SplitSkill'` for `#Microsoft.Skills.Text.SplitSkill`.
- Every skill shares one shape; set the properties that apply to the chosen `type`.
- `SynonymMap.synonyms` is an array of rules rather than a newline-delimited string.
- `DataSource.connectionString` replaces `credentials.connectionString`, and
  `userAssignedIdentity` takes a resource ID in place of the REST `identity` object.
- `Skillset.aiServices` (`subdomainUrl`, optional `key`) replaces `cognitiveServices`. Without a key,
  the search service bills through its managed identity.
- Field mapping function parameters (`useHttpServerUtilityUrlTokenEncode`, `delimiter`, `position`, ...)
  sit directly on `mappingFunction`.
- Index fields nest up to three levels deep (`fields` → `fields` → `fields`).

Secrets (`apiKey`, `accessToken`, `connectionString`, skill and vectorizer `apiKey`, `aiServices.key`)
are secure properties. They are sent to the service but never echoed back into deployment state.

Skill types and settings not modelled by this extension fail reads with `UnsupportedDefinition` rather
than silently dropping data.

### Updating indexes

The search service can add fields to an index but can't remove them, or change most attributes of an
existing field (`type`, `key`, `searchable`, `filterable`, `sortable`, `facetable`, `stored`,
analyzers, `dimensions`, ...). Before updating an index, the extension compares the declaration with the
existing index and fails with `IncompatibleIndexChange`, listing every incompatible change. It sends
nothing to the service.

The extension never deletes and recreates an index to apply such a change, because that would also
delete its documents. Instead, version the index name and point an `Alias` at it, as the
[`basic`](./samples/basic) sample does:

```bicep
resource index 'Index' = {
  name: 'hotels-${indexVersion}'
  fields: [ /* ... */ ]
}

resource alias 'Alias' = {
  name: 'hotels'
  indexes: [ index.name ]
}
```

Bump `indexVersion`, redeploy, reindex, then delete the old index once nothing reads from it.

## Authentication

Every resource lives inside one search service, so the service and its credential are configured
once per `extension` declaration:

```bicep
extension azureaisearch with {
  serviceName: 'contoso-search'
}
```

With no credential set, the extension authenticates using `DefaultAzureCredential`, which picks up
`az login`, environment variables, workload identity and managed identity. The service must have
[role-based access enabled](https://learn.microsoft.com/azure/search/search-security-enable-roles),
and the caller needs **Search Service Contributor** to manage these resources.

To use an explicit credential, set exactly one of:

| Property | Use for |
| --- | --- |
| `apiKey` | A search service admin key. Prefer Microsoft Entra authentication where the service allows it. |
| `accessToken` | A Microsoft Entra access token for `https://search.azure.com`. |

Set `endpoint` instead of `serviceName` to target a custom endpoint, or `endpointSuffix` (default
`search.windows.net`) for a sovereign cloud.

The search service reaches data sources and Azure OpenAI with its own identity: connection strings of
the form `ResourceId=<resource id>;` and skills or vectorizers without an `apiKey` authenticate as the
service's managed identity (or `userAssignedIdentity`), which needs the relevant data roles on those
resources.

## Build and test

```sh
dotnet build .
dotnet test
./scripts/publish.sh ./bicep-ext-azureaisearch
```

The MSTest project runs with the Microsoft Testing Platform runner. Handler tests drive the public
`IResourceHandler` entry points against an in-memory fake of the search REST API, so the Bicep ↔ REST
translation, validation, secret redaction and error mapping are covered without contacting Azure.
`TypeDefinitionTests` generates the Bicep type definition, so unsupported property types fail the
build rather than at runtime.

[`samples/bicepconfig.json`](./samples/bicepconfig.json) points at the released extension. To try a
local build, publish it and swap the reference for a relative path:

```json
"extensions": {
  "azureaisearch": "../bicep-ext-azureaisearch"
}
```

## Samples

- [`basic`](./samples/basic) creates a synonym map, an index with complex fields, a suggester and
  semantic ranking, and an alias over it.
- [`rag-pipeline`](./samples/rag-pipeline) creates a blob data source, a vector index with an Azure
  OpenAI vectorizer, a skillset that chunks and embeds documents into it with index projections, and a
  scheduled indexer. All connections use the search service's managed identity.

Deploy a sample parameter file:

```sh
az login
export SEARCH_SERVICE=<your search service name>
bicep local-deploy ./samples/basic/main.bicepparam
```

This command creates or updates real resources in the search service, replacing any that share a name
with the declared ones. Review the sample before deploying it.

Set `BICEP_TRACING_ENABLED=true` to enable verbose local-deploy tracing.

## Releasing

Releases are cut manually so that versioning stays under explicit control; pushing to `main` does
not publish anything. To release, run the **Release** workflow from the Actions tab (or with
`gh workflow run release.yml -f version=0.2.0`) and supply the exact version to publish.

The workflow validates the version, builds and tests, publishes
`br:ghcr.io/anthony-c-martin/bicep-ext-azureaisearch:<version>`, and then pushes a `v`-prefixed git
tag (`v0.2.0`) and GitHub Release. The OCI artifact is tagged with the bare version, while the git tag
carries the `v` prefix. The workflow refuses to run if the tag already exists, so published versions
are never replaced; releases must be cut from `main`.

The version supplied to the workflow is stamped into the binary via `-p:Version=`, and is what the
extension reports to Bicep. Local builds use the placeholder `0.0.1-dev` version from
[`Bicep.Extension.AzureAISearch.csproj`](./src/Bicep.Extension.AzureAISearch/Bicep.Extension.AzureAISearch.csproj).

To configure this repository's GitHub branch protection and collaborators, log in with the `gh` CLI
and run:

```powershell
./scripts/setup.ps1
```

The script obtains a token from `GITHUB_TOKEN` or `gh auth token`, authenticates to GHCR when Docker
is available, and deploys [`scripts/repo/main.bicepparam`](./scripts/repo/main.bicepparam).
