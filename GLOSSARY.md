# OpenAPI Codegen

Generates C# and TypeScript code from OpenAPI and JSON Schema documents.

## Language

**Output**:
One kind of code generated from a document: an MVC Server, a Minimal API Server, a Client, a Webhook Client, or Models (models only, for documents that supply shared schemas).
_Avoid_: File type, generator, MvcServer or MinimalApi (in prose)

**Options file**:
A YAML file that overrides a language's default generation options.
_Avoid_: Config, schema options, configuration

**Manifest**:
A file, shared by the C# and TypeScript generators, that lists documents and their deeper settings (schema dialects, which paths to import, name overrides) without editing the documents themselves.

### C# server generation

**Handler interface**:
The interface the Minimal API Server output generates for one operation, `I{Operation}Handler`, which the app implements and registers. Each request resolves the handler of its operation.
_Avoid_: Handler, API interface, controller

**Result type**:
The type a server operation returns, generated with a factory method for each documented response: the MVC Server's `…ActionResult` or the Minimal API Server's `…Result`.
_Avoid_: Response type, action result (for the Minimal API Server)

### C# `oneOf` generation

**Record output**:
A `oneOf` generated as a record with one nullable member per case.
_Avoid_: Type union model, one-of model

**Union output**:
A `oneOf` generated as a C# `union` type.
_Avoid_: Type union model, one-of model
