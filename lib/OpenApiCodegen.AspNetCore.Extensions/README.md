Adds ASP.NET Core support leveraged by servers that the DarkPatterns.OpenApiCodegen.CSharp nuget package generates.

- `OpenApiSecurityRequirement`, `RequireOpenApiSecurity` and `OpenApiSecurityAttribute`
    - Requires a request to satisfy any one of an operation's OpenAPI security requirements, with OAuth2 and OpenID Connect scopes. Generated Minimal API endpoints (`RequireOpenApiSecurity`) and MVC actions (a `SecurityRequirementsAttribute` derived from `OpenApiSecurityAttribute` for each document) use it when ASP.NET Core's `RequireAuthorization` or `[Authorize]` can't express the requirements. Each document passes its own `ScopeClaimTypes`, the claim types that list scopes.
- Minimal API binding and results (`DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.MinimalApi`)
    - `RequestValue<T>` with `[FromQueryValue]`, `[FromHeaderValue]` and `[FromCookieValue]` binds cookies, and optional query and header values, as MVC does. `Base64Value` and `EnumValue<T>` parse base64 and generated enum values. `HeadersResult` and `BodyResult<T>` write the responses of generated result types.
- `AddOpenApiValidation` (.NET 11 and later)
    - Validates generated Minimal API endpoints and models against their schemas with Microsoft.Extensions.Validation, so invalid requests get 400 Bad Request without calling the handler. Call it with the other services: `builder.Services.AddOpenApiValidation();`. Below .NET 11, the Minimal API output doesn't validate requests.

## Documentation

See the [migration guide](https://github.com/darkpatternsdigital/openapi-generators/blob/main/docs/migration.md) for the version the C# generator needs.
