# Migration guide

What changes in each release, newest first, and what to do when upgrading. Each
section lists the package versions it applies to. When you skip releases, read
every section between your version and the new one.

Releases before C# 0.25.4 and TypeScript 0.13.0 aren't covered.

## C# 0.40.0, TypeScript 0.20.0

**Response headers are typed by their schema.**

- MVC and Minimal API: response factories take each header as its schema's type
  instead of `string`, such as `Ok(item, 10, null)` for an integer
  `X-Rate-Limit`. Optional headers take a nullable type; pass null to leave one
  out, as before.
- C# clients and webhook clients: a response that declares headers gains a
  `Headers` property, such as `ok.Headers.XRateLimit`, with a nested
  `ResponseHeaders` record.
- Generated C# needs `DarkPatterns.OpenApiCodegen.Json.Extensions` 0.23.0;
  older references get warning `DPDAPI002`.
- TypeScript: `StandardResponse` gains a `headers` property and a fourth type
  parameter for its type. Code that builds a response object itself, such as a
  hand-written mock typed with an operation's `Responses`, needs to add
  `headers` for responses that declare headers.
- The TypeScript adapters (fetch 0.16.0, RxJS 0.15.0, MSW 0.15.0) require
  `@darkpatternsdigital/openapi-codegen-typescript` 0.20.0, so upgrade them
  together.

## C# 0.39.0, TypeScript 0.19.0

**Clients describe each operation's security requirements, with scopes.** See
Security requirements in the [C#](getting-started/csharp.md#security-requirements)
and [TypeScript](getting-started/typescript.md#security-requirements)
getting-started guides. Requirements are now generated even when the document
doesn't declare the schemes they name.

- TypeScript: each operation's `security` changes from lists of scheme names
  (`[['user']]`) to the document's shape (`[{ user: ['items:read'] }]`). Code
  that read it takes the scheme names with `Object.keys`. `withCredentials` and
  `withSecurityCredentials` work as before.
- C#: the operations class gains a nested `SecurityRequirements` class. Unless
  `clientSecurity` is `false`, an operation named `SecurityRequirements` is
  renamed to avoid it.
- The TypeScript adapters (fetch 0.15.0, RxJS 0.14.0, MSW 0.14.0) require
  `@darkpatternsdigital/openapi-codegen-typescript` 0.19.0, so upgrade them
  together.

## C# 0.38.0, TypeScript 0.18.0

**Clients can send credentials for `securitySchemes`.** For a document with
security schemes, C# clients gain a `…Credentials` record and a
`…CredentialsExtensions` class named after the document's title, and TypeScript
clients gain `credentials.ts`. See Credentials in the
[C#](getting-started/csharp.md#credentials) and
[TypeScript](getting-started/typescript.md#credentials) getting-started guides.
Existing calls are unchanged.

- If one of the new C# names collides with a model in the same namespace, set
  `clientSecurity: false` in the document's options.
- The TypeScript adapters (fetch 0.14.0, RxJS 0.13.0, MSW 0.13.0) require
  `@darkpatternsdigital/openapi-codegen-typescript` 0.18.0, so upgrade them
  together.

## C# 0.37.0, AspNetCore.Extensions 0.2.0

**MVC servers enforce alternatives and scopes with
`DarkPatterns.OpenApiCodegen.AspNetCore.Extensions`.** The
`SecurityRequirementsAttribute` generated into each `…SecuritySchemes` class
now derives from `OpenApiSecurityAttribute` in the package, which runs the same
checks as the Minimal API output. Each alternative now starts from the
request's original user rather than the one a failed alternative authenticated.

- Projects with operations whose security requirements are alternatives, or
  have OAuth2 or OpenID Connect scopes, need a reference to
  `DarkPatterns.OpenApiCodegen.AspNetCore.Extensions` 0.2.0 or later. Without
  it, the build reports warning `DPDAPI006` at the document and the generated
  code doesn't compile.
- `SecurityRequirementsAttribute` is generated only for documents with such
  operations. Code that refers to it in other documents no longer compiles.
- `ScopeClaimTypes` is gone from the `…SecuritySchemes` classes; add claim
  types that list scopes to `OpenApiSecurityRequirement.ScopeClaimTypes` in the
  package instead, which the Minimal API output already uses.

## C# 0.36.0

**MVC servers declare optional values as `IOptional<T>?`.** The abstract
methods of generated controllers already received `null` for an omitted
optional body or form field, but declared the parameter as non-nullable
`IOptional<T>`. Overrides now see `IOptional<T>?`, as the Minimal API output
declares them. Change each override's optional parameters to `IOptional<T>?`.
Until then, they compile with warning CS8765, which fails builds that treat
warnings as errors.

## C# 0.35.0

**New: a Minimal API server output.** List a document as
`OpenApiSchemaMinimalApi` to generate ASP.NET Core Minimal API endpoints
instead of MVC controllers. It needs the new
`DarkPatterns.OpenApiCodegen.AspNetCore.Extensions` package (warning
`DPDAPI006` without it), and validates requests only on .NET 11 (warning
`DPDAPI007` below it). Existing outputs are unchanged. See
[Minimal API server](./reference/csharp-minimal-api.md).

## C# 0.34.0

**`oneOf` models are System.Text.Json union types on .NET 11.** Projects that
target .NET 11 or later get them automatically. Errors inside a case then
report the property's full path, which ASP.NET Core uses as the `ModelState`
key. Each record gains a constructor for each case and a `Value` property, and
loses its nested `JsonConverter` class. Code that uses that class stops
compiling; set `jsonUnions: false` in an options file to keep it. Below .NET 11,
you can opt in with System.Text.Json 11 and PolySharp. See
[`oneOf` and System.Text.Json unions](./reference/csharp-options.md#oneof-and-systemtextjson-unions).

**Deserializing a `oneOf` throws `JsonException` when the value matches more
than one case.** Before, the first matching case was used. A value still
matches a case when it deserializes as that case and passes its validation.

**Invalid `oneOf` values with a `discriminator` throw `JsonException`.** Before,
a value that wasn't an object threw `InvalidOperationException`, a missing
discriminator threw `NullReferenceException`, and a discriminator that wasn't a
string threw `InvalidOperationException`.

**An error inside a `oneOf` case with a `discriminator` has the path of the
`oneOf` value.** Before, the path was relative to the case (`$.bark` for a
`oneOf` at `$.pets[0]`). The message now includes the path inside the case.

**Serializing a `oneOf` writes the case that is set.** A `oneOf` whose cases
aren't objects, such as an integer or a string, now compiles and serializes;
before, it didn't compile. A record with no case set is written as `null`. If
several cases are set, only the first is written; before, object cases were
merged.

## C# 0.33.0, Json.Extensions 0.22.0, TypeScript 0.17.0, fetch 0.13.0, RxJS 0.12.0, MSW 0.12.0

**Upgrade `DarkPatterns.OpenApiCodegen.Json.Extensions` to 0.22.0** along with
the C# package. With an older version, the build reports warning `DPDAPI002`
and generated code may not compile.

**OpenAPI 3.0 documents are now validated against the whole OpenAPI 3.0
schema.** Before, only the document's top level was checked, so documents that
break the specification were still generated. Now they are reported as errors
(C# `DPD_JSON_*` diagnostics, which fail the build; the TypeScript generator
prints them and writes no files). Common causes are a response without
`description`, an operation without `responses`, `info` without `title` or
`version`, a path parameter without `required: true`, both `example` and
`examples` on the same object, unknown properties (other than `x-` extensions),
and values of the wrong type, such as `email: 5`. Fix the document to match the
specification.

**MVC servers apply document-level `security`.** An operation without its own
`security` now requires the document's security requirements. Before, it was
anonymous. To keep an operation anonymous, give it `security: []`.

**MVC servers enforce security requirements as the OpenAPI spec describes.**
The policy for each security scheme is still named after the scheme, so
existing `AddPolicy` calls keep working. Each scheme that every requirement
of an operation needs gets an `[Authorize]` attribute for its policy, so
tools that only know `[Authorize]` still see it. When that doesn't cover the
requirements, because they're alternatives or have OAuth2 or OpenID Connect
scopes, the operation also gets the generated `SecurityRequirementsAttribute`
filter. It's in the `…SecuritySchemes` class named after the document's
`info.title`, such as `PetStoreSecuritySchemes`. Identical requirements count
once, so a scheme listed twice with scopes that aren't checked still gets
only `[Authorize]`.

- **Several requirements are alternatives.** A request that satisfies any one
  of them is allowed. Before, each became its own `[Authorize]`, and the
  request had to satisfy all of them. Schemes that only some alternatives use
  no longer get `[Authorize]`.
- **Several schemes in one requirement must all be satisfied.** Each gets its
  own `[Authorize]`. Before, they became one policy named `"A,B"`, which threw
  because no such policy exists.
- **OAuth2 and OpenID Connect scopes are required.** The user needs a claim
  listing each scope, separated by spaces. The claim types are `scope`, `scp`
  and `http://schemas.microsoft.com/identity/claims/scope`; add others to
  that class's `ScopeClaimTypes`. Before, scopes were ignored, so
  tokens without them may now get 403. Scopes listed for other kinds of scheme,
  such as `apiKey` or `http`, still aren't checked; they're passed to the
  `securityAttribute`, as before.

**The `securityAttribute` option includes document-level `security`.** Actions
for operations that inherit the document's requirements now get the attribute
too, with those requirements as its argument.

**Optional request bodies are `IOptional<T>` in C#.** A request body is
optional unless it sets `required: true`, which is the OpenAPI default. Before,
every body was treated as required. Now an optional body is an `IOptional<T>`
in MVC server methods, C# clients and webhook clients, so code for operations
whose `requestBody` doesn't set `required: true` stops compiling until it's
updated:

- MVC servers: change the override's parameter to `IOptional<T>`. A request
  without the body reaches it as `null`; before, it got 415.
- C# clients: pass the body as `Optional.Create(body)`, or `null` to send none.

If the body is meant to be required, set `required: true` in the document
instead, and nothing changes.

**MVC servers read `text/*` and binary request bodies themselves.** A `text/*`
body with a `string` schema arrives as the request's text, and a non-JSON body
with a `format: binary` schema arrives as `Request.Body`. They returned 415
unless an input formatter was registered for them; such formatters aren't used
any more. When the body is required, a request without a `Content-Type` still
gets 415.

**C# clients send text and binary request bodies as declared.** A `text/*` body
with a `string` schema is sent as text rather than as a quoted JSON string, and
a binary (`Stream`) body is sent with its `Content-Type`. This applies to
webhook clients too.

**TypeScript clients send text and binary request bodies.** `text/plain` is now
in the default `allowedMimeTypes`, so operations that accept it get that request
body alongside any others. If you set `allowedMimeTypes` with fewer than four
entries, `text/plain` is added too, since lists merge by position. `text/*`
bodies are typed `string` and other non-JSON bodies `Blob`; they used to throw
"Non-JSON requests not supported". The fetch and RxJS adapters send them as
given, and send no body when an optional body is left out, rather than
`"null"`. The fetch adapter's `FetchRequest.body` is now
`URLSearchParams | string | Blob | undefined`, so custom fetch implementations
typed against the old type may need updating. The MSW adapter matches text
bodies by their text, `Blob` bodies by their bytes, and a left-out optional
body as an empty request, instead of parsing every body as JSON.

**MVC server methods for operations without an `operationId` are named from
the method and path.** An operation with a request body and no `operationId`
generated an abstract method named `_`. It's now named like its action result,
such as `PostWidgets`. Rename the override.

**The MVC server enforces more JSON Schema validation keywords**, so requests
that used to pass can now fail model validation, which returns 400 with
`[ApiController]`. Newly enforced on parameters, request bodies and model
properties:

- `minimum` without `maximum`, and `maximum` without `minimum`. Before, `[Range]`
  was only emitted when both were set.
- OpenAPI 3.0's boolean `exclusiveMinimum` and `exclusiveMaximum`. Before,
  ranges were always inclusive, and `exclusiveMaximum` wasn't recognized at all.
- `multipleOf`, `minItems`, `maxItems`, `uniqueItems`, `minProperties` and
  `maxProperties`.

Inclusive ranges with both bounds still use `[Range]`. One-sided and exclusive
bounds use the new `[Minimum]` and `[Maximum]` attributes, and the other
keywords use `[MultipleOf]`, `[UniqueItems]`, `[MinProperties]` and
`[MaxProperties]`. They all come from Json.Extensions, so **generated code needs
Json.Extensions 0.22.0 or later**. With an older reference, the build reports
`DPDAPI002`. Generated models used by clients get the same attributes.

**Status code ranges (`2XX`, `4XX`, …) are no longer ignored.** Before, a
response for a range was dropped, so only documents with ranges change. An
explicit status code still takes precedence over a range, and a range over
`default`.

- MVC server: each range gets a factory named for its class (`Informational`,
  `Successful`, `Redirection`, `ClientError` or `ServerError`) that takes the
  status code, such as `ClientError(404, error)`. It throws
  `ArgumentOutOfRangeException` for a status code outside the range.
- C# client: a status code in a range parses into a return type of the same
  name, with its `Body`, instead of the `default` response or the base return
  type. Code that handled those responses through `OtherStatusCode` or the base
  type should check for the new type.
- TypeScript: a status code in a range keeps its number as `statusCode`
  instead of `'other'`, and its `data` is typed by the range's schema. Code that
  checked for `'other'` to handle those responses should check the status code.
  Generated code imports the new `StatusCodeRange` type, so upgrade the runtime
  package with the generator.

**C# and TypeScript clients send cookie parameters.** Parameters with
`in: cookie` are sent in a `Cookie` header, as `name=value` pairs joined with
`; ` and with values URL-encoded. They were accepted but dropped before. If you
added these cookies yourself, such as through a `CookieContainer` or a fetch
wrapper, stop, or the server may receive them twice. Browsers don't let fetch
set `Cookie`, so there the header is still left out.

**TypeScript's `HttpMethod` includes `'TRACE'`.** Code that switches over every
`HttpMethod` needs a `'TRACE'` case.

**Each output of a file uses its own metadata.** When the same file is listed as
more than one of `OpenApiSchemaMvcServer`, `OpenApiSchemaClient` and
`OpenApiSchemaWebhookClient`, each output now uses its own `Namespace`, `Link`,
`PathPrefix` and `Configuration`. Before, all outputs used the first value set,
in the order `JsonSchemaDocument`, `OpenApiSchemaMvcServer`,
`OpenApiSchemaClient`, `OpenApiSchemaWebhookClient`. If your items for one file
set different values, the controllers or client methods may move to the
namespace their own item names. Models don't move. To keep the old namespace,
set the same `Namespace` (or `Link`) on every item for the file. Nothing changes
for files listed once, or listed with the same metadata on every item.

**A file listed twice as the same item type is generated.** With the same
metadata on both items, it's generated as if listed once; before, nothing was
generated for it. With different `Namespace`, `Link` or `PathPrefix` values,
the build reports `DPD_OPENAPI_CS_002`.

## C# 0.32.0, Json.Extensions 0.21.0, TypeScript 0.16.0, fetch 0.12.0, RxJS 0.11.0, MSW 0.11.0

**The C# generator needs Roslyn 4.8 or later**, which ships with the .NET 8 SDK
and Visual Studio 2022 17.8. The builds for Roslyn 3.11, 4.0 and 4.1 are gone.
With an older compiler, such as the .NET 6 or 7 SDK or an older Visual Studio,
no code is generated and the build fails on the missing types. Update the SDK
or Visual Studio.

**Failures to load the C# generator are reported as `DPDAPI003`**, with the
whole exception. Before, Roslyn reported that it couldn't create the generator,
without the exception's details.

**The TypeScript generator needs the .NET 10 runtime or later**, both from npm
and as a .NET tool. It needed .NET 8 before. It also runs on later runtimes,
such as .NET 11, without .NET 10 installed. Update CI images and developer
machines that only have the .NET 8 runtime.

**The fetch, RxJS and MSW adapters require TypeScript 0.16.0**, so upgrade them
together. Nothing else changes in them.

**Json.Extensions targets .NET Standard 2.0, .NET 8 and .NET 10.** Projects on
.NET 6, .NET 7 or .NET Standard 2.1 use the .NET Standard 2.0 build. Nothing
needs to change.

## C# 0.31.2

**Generator failures are reported as `DPDAPI003`.** When code generation throws,
the build reports warning `DPDAPI003` with the whole exception, including inner
exceptions and stack traces, instead of Roslyn's `CS8785`, which only gave the
exception's type and message. Builds that suppress `CS8785` should suppress
`DPDAPI003` too.

## C# 0.31.1

**Default namespace for items without `Link` or `Namespace`.** An item inside
the project folder with neither `Link` nor `Namespace`, such as
`<OpenApiSchemaMvcServer Include="Api/petstore.yaml" />`, generated code with an
empty namespace that didn't compile. Its namespace is now the root namespace
plus the file's folders (`MyApp.Api`), as documented. Items that set `Link` or
`Namespace` aren't affected.

## C# 0.31.0, TypeScript 0.15.0, fetch 0.11.0, RxJS 0.10.0

**Clients read non-JSON responses.** Before, the clients parsed response bodies
as JSON, which threw for anything else.

- C#: a `text/*` response has a `string` `Body`. Other non-JSON responses,
  including binary types, have an `HttpContent` `Body`. **A binary response
  that declared a `Stream` `Body` now declares `HttpContent`;** call
  `ReadAsStreamAsync()` on it. `application/xml` responses, which used to be
  returned as the base `…ReturnType`, now have their own subtype, so `switch`
  statements over the result may need new cases.
- TypeScript: `text/*` data is a `string`, and other non-JSON data is a `Blob`.
  Responses of every media type now appear in the result types
  (`allowedMimeTypes` only limits request bodies), so code that switches over
  the responses may need new cases.

**Response media types match more reliably.** In C#, media types match
regardless of case, ranges such as `text/*` in the document work, and a response
without a `Content-Type` no longer throws. In TypeScript,
`application/json; charset=utf-8` now matches `application/json`, `mimeType`
is the media type without parameters, and in the fetch and RxJS adapters an
empty body with a JSON `Content-Type` is treated as no body.

## TypeScript 0.14.1, MSW 0.10.0

**Responses without a body are typed `undefined`.** For a response with no
content, such as a 204, `data` was typed `unknown` and is now `undefined`. Code
that used it never received a value, so only types change.

**The MSW adapter mocks more kinds of responses.**

- Responses without a body, such as
  `{ statusCode: 204, mimeType: '', data: undefined }`. Before, every response
  was sent as JSON.
- Non-JSON responses, sent as given with their `mimeType` as the
  `Content-Type`.
- Response `headers`, which were ignored.
- Default (`'other'`) responses, sent with the new `status` property, or 500
  if it isn't set. Before, they used status 0, which failed.

## C# 0.30.0, Json.Extensions 0.20.0, TypeScript 0.14.0, fetch 0.10.0, MSW 0.9.1

**Upgrade `DarkPatterns.OpenApiCodegen.Json.Extensions` to 0.20.0** along with
the C# package. With an older version, the build reports warning `DPDAPI002`
and generated code may not compile.

**C# clients format parameter and form values for OpenAPI.** Path, query,
header and form values no longer depend on the current culture: dates are ISO
8601, numbers use a decimal point, booleans are lowercase, enums send their
OpenAPI value, `format: byte` values are base64, and a space in a path segment
is sent as `%20` rather than `+`. Optional form fields and headers that aren't
set are left out instead of throwing. Servers that accepted the old formats by
accident may need checking.

**C# webhook clients send query parameters.** They were dropped before.

**TypeScript clients send forms URL-encoded.** Form bodies were sent as
multipart data under a URL-encoded `Content-Type`, which servers couldn't parse.
They're now `URLSearchParams`. A `null` value is sent empty, not as the string
`"null"`. The fetch adapter takes `mimeType` for non-JSON request bodies, like
the RxJS adapter.

## C# 0.29.1

**Optional form fields bind.** Optional fields in
`application/x-www-form-urlencoded` request bodies failed MVC model binding.
They now arrive as `IOptional` values, and an empty nullable field arrives as
present with a `null` value.

## C# 0.29.0

**New `OpenApiSchemaModels` item** for OpenAPI documents that only supply
shared schemas. If you registered such a document as `OpenApiSchemaMvcServer`
with a dummy `PathPrefix` just to get model names, switch to:

```xml
<OpenApiSchemaModels Include="shared.yaml" Namespace="MyApp.Shared" />
```

Keep the same `Namespace` or `Link`, and the models keep their names and
namespace. The unused controllers, `AddOpenApi…` method and security policies
for that document are no longer generated, so check nothing referenced them.

## C# 0.28.1, TypeScript 0.13.1

**Source comments use relative paths.** Comments naming the source of
generated code, such as
`// Generated from schema: ../../schemas/api.yaml#/components/schemas/Foo`, are
relative to the project (C#) or to the folder the CLI runs in (TypeScript)
instead of absolute. They're the same on every machine. Checked-in generated
code gets a one-time diff.

## C# 0.28.0

**Generated action results expose what they return.** `UnderlyingResult` is the
`IActionResult` (an `ObjectResult`, a `StatusCodeResult`, or the one passed to
`Unsafe`), and `Headers` holds the headers that will be added. Tests that read
the private `original` and `headers` fields through reflection can use these
instead. The private fields aren't a supported contract.

## C# 0.27.0, TypeScript 0.13.0

**Path-level parameters apply to every operation.** Parameters declared on a
path, rather than on each operation, were ignored. They now appear in every
operation under that path, so controller methods and client calls for those
operations gain parameters. An operation's own parameter with the same name and
location wins.

## C# 0.26.0, Json.Extensions 0.19.0

**Upgrade `DarkPatterns.OpenApiCodegen.Json.Extensions` to 0.19.0 or later.**

**Optional values are validated.** Optional properties and parameters with
`minLength`, `maxLength`, `pattern`, `minimum` or `maximum` now get normal
model validation errors for invalid values. Before, validation threw, or with
`pattern` checked the wrong text. Tests that expected an exception or a 500 for
such input will see a validation failure.

## C# 0.25.4

**C# client header parameters use their OpenAPI name.** Header parameters were
sent with an empty name, which threw. They now work.
