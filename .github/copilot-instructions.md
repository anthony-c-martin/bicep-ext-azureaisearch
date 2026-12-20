# Agent Instructions

## Model Authoring
* Bicep model classes should follow standard C# naming conventions, with properties defined using PascalCase. This ensures the types shown in Bicep are using camelCase.
* Model properties mirror the Azure AI Search REST API property names, so most conversions are a plain JSON round trip (`SearchJson`) into the `Azure.Search.Documents` models. Handlers only override `ToRest`/`FromRest` for shapes Bicep can't express, such as `@odata.type` discriminators.
* Enum members are serialized verbatim, so declare them with the REST casing (e.g. `hnsw`, `azureblob`, `@default`).
* Only `string`, `int`, `bool`, enums, arrays, `Dictionary<string, T>` and nested classes can be represented in the Bicep type system. There is no `double`, `long`, free-form object or discriminated union.
* Recursive types are not supported, which is why index fields nest through `IndexField` → `IndexSubField` → `IndexLeafField`.
* Mark secrets with `isSecure: true` and clear them in the handler's `Redact` override, so they are never echoed back to the deployment.

## Iterating
To iterate on changes to the extension (e.g. changing or adding models or handlers), use the following flow:
* Make changes
* Build the solution using `dotnet build .`. This'll typically run a lot faster for catching C# errors than running a full publish.
* Run `dotnet test`. `TypeDefinitionTests` generates the Bicep type definition, so unsupported property types fail here rather than at runtime. Handler tests run against `FakeSearchService`, an in-memory fake of the REST API.
* Run `./scripts/publish.sh ./bicep-ext-azureaisearch` to publish the self-contained extension to `./bicep-ext-azureaisearch`.
* Point `./samples/bicepconfig.json` at the local build (`"azureaisearch": "../bicep-ext-azureaisearch"`) and check the samples for warnings or errors by running `bicep lint --pattern './samples/**/*.bicepparam'`. Error code BCP427 is expected, as the referenced environment variables are not set - ignore this.

## Verifying end-to-end
There is no emulator for Azure AI Search. To verify against real Azure, ask the user to select a sample and a search service to run against, and be very clear that this will actually interact with the external environment and can be destructive - resources that share a name with a declared resource are replaced. Always deploy twice: the second deployment exercises the update path, including the incompatible index change check. If running into errors, turn on verbose tracing with the env var `BICEP_TRACING_ENABLED` set to `true`.

After making changes, if relevant, add or update samples.
