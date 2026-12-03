# C# Minimal API server

`OpenApiSchemaMinimalApi` generates an ASP.NET Core
[Minimal API](https://learn.microsoft.com/aspnet/core/fundamentals/minimal-apis)
server, as an alternative to the MVC controllers of `OpenApiSchemaMvcServer`.
Models are the same as for the other items.

## Setup

The generated code uses two runtime packages besides the generator:

```xml
<ItemGroup>
	<PackageReference Include="DarkPatterns.OpenApiCodegen.Json.Extensions" Version="0.22.0" />
	<PackageReference Include="DarkPatterns.OpenApiCodegen.AspNetCore.Extensions" Version="0.1.0" />
	<PackageReference Include="DarkPatterns.OpenApiCodegen.CSharp" Version="0.35.0" PrivateAssets="All" />

	<OpenApiSchemaMinimalApi Include="Api/petstore.yaml" PathPrefix="/api" />
</ItemGroup>
```

Without `DarkPatterns.OpenApiCodegen.AspNetCore.Extensions`, the build reports
warning `DPDAPI006` at the document. The item takes the same metadata as
`OpenApiSchemaMvcServer`: `Namespace`, `Link`, `PathPrefix`, `Configuration`
and `SchemaId`. See [MSBuild items and metadata](./csharp-msbuild.md).

## Implementing the API

Operations are grouped by path, as the MVC output groups them into controllers.
For each group, the generator writes:

- An interface, such as `IPetsApi`, with a method for each operation.
- A result type for each operation, nested in the interface, such as
  `IPetsApi.FindPetsResult`. It has a factory method for each documented
  response, and `Unsafe` for any other `IResult`. Like MVC's `…ActionResult`,
  it has `Headers` and `UnderlyingResult` for tests.
- A `Map{Group}` extension method on `IEndpointRouteBuilder`, such as
  `MapPetsApi`, that maps every route of the group.

Implement the interface and register it with the services. Each request
resolves it from the request's services, so it can be scoped:

```csharp
public class PetsApi(PetStore store) : IPetsApi
{
	public async Task<IPetsApi.FindPetsResult> FindPets(IOptional<IEnumerable<string>>? tags, IOptional<int>? limit)
	{
		var pets = await store.FindPets(tags, limit);
		return IPetsApi.FindPetsResult.Ok(pets);
	}
}
```

```csharp
builder.Services.AddScoped<IPetsApi, PetsApi>();

var app = builder.Build();
app.MapPetsApi();
```

The `Map…` method returns the group's `RouteGroupBuilder`, so you can add
conventions to all of its routes, such as `RequireRateLimiting(…)` or
`DisableAntiforgery()`.

## Optional values

Every optional value reaches the handler as
`IOptional<T>?` from `DarkPatterns.OpenApiCodegen.Json.Extensions`: `null` when
it was omitted, and `Optional.Create(value)` when it was sent, even when the
value itself is `null`. This covers optional bodies, form fields, and query,
header and cookie parameters. An empty query, header or cookie value counts as
omitted.

## Security

Endpoints enforce the operation's `security` requirements, or the document's,
as the MVC output does:

- Each scheme that every requirement needs becomes
  `RequireAuthorization("Scheme")`, so tools that read ASP.NET Core
  authorization see it.
- An empty requirement (`- {}`) becomes `AllowAnonymous()`. The policies still
  authenticate the user when they can.
- Alternatives, and OAuth2 and OpenID Connect scopes, use
  `RequireOpenApiSecurity` from `DarkPatterns.OpenApiCodegen.AspNetCore.Extensions`.
  The authorization middleware checks it before the request is bound.

Register an authorization policy named after each security scheme, as for the
MVC output. Policies must be registered before the routes are mapped.

## Validation

On .NET 11 and later, requests are validated against their schemas with
Microsoft.Extensions.Validation. `AddOpenApiValidation` comes from
`DarkPatterns.OpenApiCodegen.AspNetCore.Extensions`; without that package,
models aren't generated with validation. Add it with the other services:

```csharp
builder.Services.AddOpenApiValidation();
```

Invalid requests get 400 Bad Request with a validation problem, and the handler
isn't called. Parameters, request bodies and the models they contain, including
models in arrays, maps and `oneOf` cases, are validated with the same
constraints as the MVC output.

Below .NET 11, requests aren't validated, and the build reports warning
`DPDAPI007` at each Minimal API document. .NET's own `AddValidation()` can't
validate generated code, because its source generator doesn't see code from
other generators.

## Forms

Endpoints with `application/x-www-form-urlencoded` bodies bind form fields
with `[FromForm]`, which ASP.NET Core protects from cross-site request forgery.
Either set up antiforgery (`AddAntiforgery()` and `UseAntiforgery()`), or turn
it off for the group:

```csharp
app.MapPetsApi().DisableAntiforgery();
```

Without either, form requests fail with 500 Internal Server Error.

## Differences from the MVC output

| Request | MVC output | Minimal API output |
| :------ | :--------- | :----------------- |
| Invalid request | The action is called, with errors in `ModelState` | 400 Bad Request on .NET 11 (not validated below it) |
| Missing required JSON body | 415 Unsupported Media Type | 400 Bad Request |
| Form field that can't be parsed | The action is called, with an error in `ModelState` | 400 Bad Request |
| Form post with no fields (an empty body) | The action is called, with every field missing | 400 Bad Request |
| Optional query, header or cookie parameter | A nullable value | `IOptional<T>?`, with an empty value omitted |
| Form endpoints | No antiforgery by default | Need antiforgery set up, or `DisableAntiforgery()` |

## Known gaps

- Cookies and optional query and header parameters bind through `RequestValue<T>`
  from `DarkPatterns.OpenApiCodegen.AspNetCore.Extensions` rather than ASP.NET
  Core's binding attributes, so they're missing from OpenAPI documents that
  ASP.NET Core generates from the endpoints.
- `multipart/form-data` bodies are bound as JSON, as in the MVC output.
- Native AOT isn't supported yet.
