# Server Interfaces examples

This folder contains examples that demonstrate the .NET Server generation capabilities of these generators.

- `ServerInterfacesExample` and `ServerInterfacesExample.Oauth`: MVC servers (`OpenApiSchemaMvcServer`).
- `MinimalApiExample`: a Minimal API server (`OpenApiSchemaMinimalApi`) for `schemas/petstore.yaml`, on .NET 11. The [Minimal API reference](../../docs/reference/csharp-minimal-api.md) takes its code samples from it.

## Building with a specific version

Sometimes, you want to build the example with a specific version, rather than what is in source control. (For example, a package from a PR.) From the command line, run:

```sh
dotnet build /p:UseProjectReferences=false /p:OpenApiMvcServerFullVersion=<your-version-here>
```

The other packages take `OpenApiJsonExtensionsFullVersion` and, for `MinimalApiExample`, `OpenApiAspNetCoreExtensionsFullVersion`.

## Building entirely locally

```sh
dotnet build
```
