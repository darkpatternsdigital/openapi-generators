Adds ASP.NET Core support leveraged by servers that the DarkPatterns.OpenApiCodegen.CSharp nuget package generates.

- Minimal API binding and results (`DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.MinimalApi`)
    - `RequestValue<T>` with `[FromQueryValue]`, `[FromHeaderValue]` and `[FromCookieValue]` binds cookies, and optional query and header values, as MVC does. `Base64Value` and `EnumValue<T>` parse base64 and generated enum values. `HeadersResult` and `BodyResult<T>` write the responses of generated result types.

## Documentation

See the [migration guide](https://github.com/darkpatternsdigital/openapi-generators/blob/main/docs/migration.md) for the version the C# generator needs.
