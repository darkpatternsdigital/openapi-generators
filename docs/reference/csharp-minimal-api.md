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
and `SchemaId`. See [MSBuild items and metadata](./csharp-msbuild.md). Without
`Namespace`, the generated types go in the project's `RootNamespace` followed by
the document's folders, such as `MyApp.Api` for the item above; see
[Namespaces](./csharp-msbuild.md#namespaces).

## Implementing the API

The samples on this page come from
[`examples/dotnetcore-server-interfaces/MinimalApiExample`](../../examples/dotnetcore-server-interfaces/MinimalApiExample),
which implements [`schemas/petstore.yaml`](../../schemas/petstore.yaml), a
document titled "Swagger Petstore". To read the generated code itself, see
[Seeing the generated code](./csharp-msbuild.md#seeing-the-generated-code).

For each operation, the generator writes a **handler interface**, named
`I{Operation}Handler` after the operation: `IFindPetsHandler` for
`operationId: findPets`. It has one method, or one for each content type when
the request body has several. Each method takes the operation's parameters and
request body, then the request's `HttpContext` and a `CancellationToken` that is
canceled when the request is aborted. Implement each handler interface in its own
class:

<!-- snippet: minimal-api-handler -->
<a id='snippet-minimal-api-handler'></a>
```cs
public class FindPetsHandler(PetStore store) : IFindPetsHandler
{
	public async Task<IFindPetsHandler.FindPetsResult> FindPets(IOptional<IEnumerable<string>>? tags, IOptional<int>? limit, HttpContext httpContext, CancellationToken cancellationToken)
	{
		var pets = store.Find(tags?.Value ?? [], limit is { Value: var max } ? max : int.MaxValue);
		return IFindPetsHandler.FindPetsResult.Ok(pets);
	}
}
```
<sup><a href='/examples/dotnetcore-server-interfaces/MinimalApiExample/Handlers/FindPetsHandler.cs#L10-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-minimal-api-handler' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

For each document, the generator writes one class of `IEndpointRouteBuilder`
extension methods, named after the document's `info.title`. The title becomes a
PascalCase identifier, followed by `Api` unless it already ends with "API": a
document titled "Swagger Petstore" gets `MapSwaggerPetstoreApi`, which maps
every route of the document, and `RequireSwaggerPetstoreApiHandlers`.

Register each handler class for its interface, as transient. Each request
resolves its operation's handler once, from the request's services, so a
handler can depend on scoped services:

<!-- snippet: minimal-api-registration -->
<a id='snippet-minimal-api-registration'></a>
```cs
builder.Services.AddTransient<IFindPetsHandler, FindPetsHandler>();
builder.Services.AddTransient<IAddPetHandler, AddPetHandler>();
builder.Services.AddTransient<IFindPetByIdHandler, FindPetByIdHandler>();
builder.Services.AddTransient<IDeletePetHandler, DeletePetHandler>();
builder.Services.AddOpenApiValidation();

var app = builder.Build();
app.MapSwaggerPetstoreApi();
app.RequireSwaggerPetstoreApiHandlers();
```
<sup><a href='/examples/dotnetcore-server-interfaces/MinimalApiExample/Program.cs#L10-L20' title='Snippet source file'>snippet source</a> | <a href='#snippet-minimal-api-registration' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

An operation whose handler isn't registered answers 501 Not Implemented.
`Require…ApiHandlers` makes that a startup error instead: it throws, naming every
unregistered handler.

The `Map…Api` method returns the document's `RouteGroupBuilder`, so you can add
conventions to all of its routes, such as `RequireRateLimiting(…)` or
`DisableAntiforgery()`. Unlike the MVC output, operations aren't grouped into
controllers, so `x-dotnet-mvc-server-controller` doesn't apply.

## Results

Each operation's **result type** is nested in its handler interface, such as
`IFindPetsHandler.FindPetsResult`. It implements `IResult`, and has a factory
method for each documented response, named from the response's key:

| Response key | Factory method |
| :----------- | :------------- |
| A status code, such as `200` or `204` | Its name: `Ok(body)`, `NoContent()`. A code without a standard name, such as `299`, gives `StatusCode299(…)`. |
| A range, such as `2XX` | Its class: `Informational`, `Successful`, `Redirection`, `ClientError` or `ServerError`, taking the status code first: `Successful(202, body)` |
| `default` | `OtherStatusCode(statusCode, body)`, for any status code |

A response with several content types gets a factory for each, named with the
media type first: `TextPlainOk(…)` and `ApplicationJsonOk(…)`. A response
without a body takes no body argument, and each response header adds a `string`
argument after the body.

To return a status code the document doesn't list, use `OtherStatusCode` when the
operation has a `default` response:

<!-- snippet: minimal-api-other-status-code -->
<a id='snippet-minimal-api-other-status-code'></a>
```cs
public class FindPetByIdHandler(PetStore store) : IFindPetByIdHandler
{
	public async Task<IFindPetByIdHandler.FindPetByIdResult> FindPetById(long id, HttpContext httpContext, CancellationToken cancellationToken) =>
		store.Get(id) is { } pet
			? IFindPetByIdHandler.FindPetByIdResult.Ok(pet)
			// The document doesn't list 404, but its default response covers any status code
			: IFindPetByIdHandler.FindPetByIdResult.OtherStatusCode(StatusCodes.Status404NotFound, new Error(404, $"No pet {id}"));
}
```
<sup><a href='/examples/dotnetcore-server-interfaces/MinimalApiExample/Handlers/FindPetByIdHandler.cs#L8-L17' title='Snippet source file'>snippet source</a> | <a href='#snippet-minimal-api-other-status-code' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Otherwise, use `Unsafe`, which takes any `IResult`, such as
`IFindPetByIdHandler.FindPetByIdResult.Unsafe(Results.NotFound())`. Like MVC's `…ActionResult`, the
result type has `Headers` and `UnderlyingResult` for tests.

## Optional values

Every optional value reaches the handler as
`IOptional<T>?` from `DarkPatterns.OpenApiCodegen.Json.Extensions`: `null` when
it was omitted, and `Optional.Create(value)` when it was sent, even when the
value itself is `null`. This covers optional bodies, form fields, and query,
header and cookie parameters. An empty query, header or cookie value counts as
omitted.

Read them with patterns, as `FindPetsHandler` above does: `tags?.Value ?? []`,
or `limit is { Value: var max }`. When `null` is a valid value, tell it apart
from an omitted value with `TryGet` or `GetValueOrDefault`, extension methods in
the same namespace.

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
app.MapSwaggerPetstoreApi().DisableAntiforgery();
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
