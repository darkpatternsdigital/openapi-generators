Adds ASP.NET Core support leveraged by servers that the DarkPatterns.OpenApiCodegen.CSharp nuget package generates.

- `OpenApiSecurityRequirement` and `RequireOpenApiSecurity`
    - Requires a request to satisfy any one of an operation's OpenAPI security requirements, with OAuth2 and OpenID Connect scopes. Generated Minimal API endpoints use it when ASP.NET Core's `RequireAuthorization` can't express the requirements.

## Documentation

See the [migration guide](https://github.com/darkpatternsdigital/openapi-generators/blob/main/docs/migration.md) for the version the C# generator needs.
