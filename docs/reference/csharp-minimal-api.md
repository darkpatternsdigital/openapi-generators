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

For each operation, the generator writes a handler interface, such as
`IFindPetsHandler` for `operationId: findPets`. It has one method, or one for
each content type when the request body has several. Each method ends with
the request's `HttpContext` and a `CancellationToken` that is canceled when
the request is aborted. The operation's result type is nested in it, such as
`IFindPetsHandler.FindPetsResult`. The result type has a factory method for
each documented response, and `Unsafe` for any other `IResult`. Like MVC's
`…ActionResult`, it has `Headers` and `UnderlyingResult` for tests.

For each document, the generator writes one `Map…Api` extension method on
`IEndpointRouteBuilder`, named after the document's `info.title`, that maps
every route of the document. A document titled `Petstore` gets
`MapPetstoreApi`.

Implement each handler interface and register it with the services. Each
request resolves its operation's handler from the request's services, so a
handler can be scoped:

```csharp
public class FindPetsHandler(PetStore store) : IFindPetsHandler
{
	public async Task<IFindPetsHandler.FindPetsResult> FindPets(IOptional<IEnumerable<string>>? tags, IOptional<int>? limit, HttpContext httpContext, CancellationToken cancellationToken)
	{
		var pets = await store.FindPets(tags, limit, cancellationToken);
		return IFindPetsHandler.FindPetsResult.Ok(pets);
	}
}
```

```csharp
builder.Services.AddScoped<IFindPetsHandler, FindPetsHandler>();

var app = builder.Build();
app.MapPetstoreApi();
```

An operation whose handler isn't registered answers 501 Not Implemented. To
fail at startup instead, call the document's `Require…ApiHandlers` method,
such as `app.RequirePetstoreApiHandlers()`. It throws, naming every
unregistered handler.

The `Map…Api` method returns the document's `RouteGroupBuilder`, so you can add
conventions to all of its routes, such as `RequireRateLimiting(…)` or
`DisableAntiforgery()`. Unlike the MVC output, operations aren't grouped into
controllers, so `x-dotnet-mvc-server-controller` doesn't apply.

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
it off for the document:

```csharp
app.MapPetstoreApi().DisableAntiforgery();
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
