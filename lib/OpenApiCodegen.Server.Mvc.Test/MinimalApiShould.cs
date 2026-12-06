using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkPatterns.OpenApiCodegen.TestUtils;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.CSharp;

/// <summary>
/// The Minimal API output (planning #30): an interface per path group, implemented by the user and resolved
/// from DI, a result type per operation, and a generated Map method that wires every route of the group.
/// </summary>
public class MinimalApiShould
{
	// The same documents as ComprehensiveTransformsShould
	[Theory]
	[InlineData("all-of.yaml")]
	[InlineData("enum.yaml")]
	[InlineData("controller-extension.yaml")]
	[InlineData("regex-escape.yaml")]
	[InlineData("validation-min-max.yaml")]
	[InlineData("path-level-parameters.yaml")]
	[InlineData("headers.yaml")]
	[InlineData("one-of.yaml")]
	[InlineData("nullable-vs-optional.yaml")]
	[InlineData("annotations.yaml")]
	[InlineData("request-ref.yaml")]
	[InlineData("response-ref.yaml")]
	[InlineData("oas-server-http-methods.yml")]
	[InlineData("oas-server-http-trace.yml")]
	[InlineData("oas-server-paths.yml")]
	[InlineData("oas-server-responses.yml")]
	[InlineData("oas-server-validation.yml")]
	[InlineData("oas-server-no-operation-id-body.yml")]
	[InlineData("form.yaml")]
	[InlineData("validation-optional.yaml")]
	[InlineData("nullable-vs-optional-legacy.yaml")]
	[InlineData("oas-server-cookie-parameters.yml")]
	[InlineData("oas-server-request-bodies.yml")]
	[InlineData("form-and-cookie-types.yaml")]
	[InlineData("oas-server-multipart.yml")]
	[InlineData("oas-server-parameter-styles.yml")]
	[InlineData("oas-server-documentation.yml")]
	[InlineData("oas-server-integer-enum.yml")]
	[InlineData("oas-server-models.yml")]
	[InlineData("oas-server-security.yml")]
	[InlineData("oas-server-servers.yml")]
	[InlineData("oas-server-xml.yml")]
	[InlineData("oauth.yaml")]
	[InlineData("openapi-3.0-callbacks.yaml")]
	public void Compile(string name)
	{
		DynamicCompilation.GetGeneratedLibrary(name, minimalApi: true);
	}

	[Fact]
	public void Generate_a_handler_per_operation_and_a_map_method_per_document()
	{
		var sources = DynamicCompilation.GetGeneratedSources("one-of.yaml", minimalApi: true);

		Assert.Equal(
			["DPD.Controller.IAddDeclaredPetHandler.cs", "DPD.Controller.IAddPetHandler.cs", "DPD.Controller.IGetIdOrNameHandler.cs", "DPD.Controller.IGetRandomPetHandler.cs", "DPD.Controller.OneOfExampleApiEndpoints.cs"],
			sources.Keys.Where(k => k.EndsWith("Handler.cs", StringComparison.Ordinal) || k.EndsWith("Endpoints.cs", StringComparison.Ordinal)).Order());
		Assert.Contains("public interface IAddPetHandler", sources["DPD.Controller.IAddPetHandler.cs"]);
		var endpoints = sources["DPD.Controller.OneOfExampleApiEndpoints.cs"];
		Assert.Contains("public static global::Microsoft.AspNetCore.Routing.RouteGroupBuilder MapOneOfExampleApi(this global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints)", endpoints);
		Assert.Contains("[global::Microsoft.AspNetCore.Mvc.FromServices] IAddPetHandler? __handler", endpoints);
		Assert.DoesNotContain(sources.Keys, k => k.EndsWith("ControllerBase.cs"));
	}

	[Fact]
	public void Not_repeat_Api_in_the_map_method_of_a_document_titled_API()
	{
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Pets API, version: 1.0.0 }
			paths:
			  /pets:
			    get:
			      operationId: listPets
			      responses:
			        '204': { description: OK }
			""");

		Assert.Contains(result.Sources, s => s.Key == "DPD.Controller.PetsApiEndpoints.cs" && s.SourceText.Contains(" MapPetsApi(", StringComparison.Ordinal));
	}

	[Fact]
	public void Not_reserve_the_names_of_ControllerBase_members()
	{
		var sources = DynamicCompilation.GetGeneratedSources("headers.yaml", minimalApi: true);

		// Redirect is a ControllerBase method, so the MVC output names the operation _Redirect
		Assert.Contains("Task<RedirectResult> Redirect(", sources["DPD.Controller.IRedirectHandler.cs"]);
	}

	[Fact]
	public void Compile_operations_named_like_the_result_types_helpers()
	{
		// header and body would be the HeaderResult and BodyResult structs, which contain the result's helper classes;
		// the enum array covers binding each query value as an enum
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Names, version: 1.0.0 }
			paths:
			  /header:
			    get:
			      operationId: header
			      parameters:
			        - name: options
			          in: query
			          schema: { type: array, items: { type: string, enum: [a, b] } }
			      responses:
			        '200':
			          description: OK
			          content: { application/json: { schema: { type: string } } }
			  /body:
			    get:
			      operationId: body
			      responses:
			        '200':
			          description: OK
			          content: { application/json: { schema: { type: string } } }
			""");

		Assert.Empty(result.Diagnostics);
		DynamicCompilation.Compile(result.Sources.Select(s => (s.Key, s.SourceText)));
	}

	[Fact]
	public void Allow_anonymous_requests_when_a_requirement_is_empty()
	{
		// An empty requirement makes the others optional; the policies still authenticate the user when they can
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Optional, version: 1.0.0 }
			components:
			  securitySchemes:
			    Key: { type: apiKey, in: header, name: X-Key }
			paths:
			  /optional:
			    get:
			      operationId: getOptional
			      security:
			        - {}
			        - Key: []
			      responses:
			        '204': { description: OK }
			""");

		Assert.Empty(result.Diagnostics);
		var source = result.Sources.Single(s => s.Key == "DPD.Controller.OptionalApiEndpoints.cs").SourceText;
		Assert.Contains("AuthorizationEndpointConventionBuilderExtensions.AllowAnonymous(GetOptionalEndpoint);", source);
		Assert.Contains("AuthorizationEndpointConventionBuilderExtensions.RequireAuthorization(GetOptionalEndpoint, \"Key\");", source);
		Assert.DoesNotContain("RequireOpenApiSecurity", source);
		DynamicCompilation.Compile(result.Sources.Select(s => (s.Key, s.SourceText)));
	}

	[Fact]
	public void Rename_parameters_named_like_the_handler_context()
	{
		// Every handler method ends with HttpContext httpContext and CancellationToken cancellationToken
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Names, version: 1.0.0 }
			paths:
			  /context:
			    get:
			      operationId: getContext
			      parameters:
			        - { name: httpContext, in: query, required: true, schema: { type: string } }
			        - { name: cancellationToken, in: header, required: true, schema: { type: string } }
			      responses:
			        '204': { description: OK }
			""");

		Assert.Empty(result.Diagnostics);
		DynamicCompilation.Compile(result.Sources.Select(s => (s.Key, s.SourceText)));
	}

	[Fact]
	public void Convert_only_unambiguous_bodies_to_results()
	{
		// getOne's string body converts; getMany's bodies don't: two status codes share string, an array is an interface,
		// and a response with headers needs them set
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Conversions, version: 1.0.0 }
			paths:
			  /one:
			    get:
			      operationId: getOne
			      responses:
			        '200': { description: OK, content: { application/json: { schema: { type: string } } } }
			  /many:
			    get:
			      operationId: getMany
			      responses:
			        '200': { description: OK, content: { application/json: { schema: { type: string } } } }
			        '201': { description: Created, content: { application/json: { schema: { type: string } } } }
			        '202': { description: Accepted, content: { application/json: { schema: { type: array, items: { type: integer } } } } }
			        '203':
			          description: Partial
			          headers: { X-Count: { schema: { type: string } } }
			          content: { application/json: { schema: { type: integer } } }
			""");

		Assert.Empty(result.Diagnostics);
		Assert.Contains("public static implicit operator GetOneResult(string result) => Ok(result);", result.Sources.Single(s => s.Key == "DPD.Controller.IGetOneHandler.cs").SourceText, StringComparison.Ordinal);
		Assert.DoesNotContain("implicit operator", result.Sources.Single(s => s.Key == "DPD.Controller.IGetManyHandler.cs").SourceText, StringComparison.Ordinal);
		DynamicCompilation.Compile(result.Sources.Select(s => (s.Key, s.SourceText)));
	}

	[Theory]
	[InlineData("false", true)]
	[InlineData("true", false)]
	// As when the generator runs without Roslyn
	[InlineData(null, false)]
	public void Report_a_missing_reference_to_AspNetCore_Extensions(string? referenced, bool expected)
	{
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Reference, version: 1.0.0 }
			paths:
			  /value:
			    get:
			      operationId: getValue
			      responses:
			        '204': { description: OK }
			""", referenced == null ? [] : new() { ["compilation.aspNetCoreExtensions"] = referenced });

		var diagnostics = result.Diagnostics.Where(d => d.Id == "DarkPatterns.OpenApiCodegen.CSharp.IncludeAspNetCoreExtensionsDiagnostic").ToArray();
		Assert.Equal(expected, diagnostics.Length == 1);
		Assert.All(diagnostics, d => Assert.EndsWith("minimal-api.yaml", d.Location.FilePath));
	}

	[Theory]
	[InlineData("false", true)]
	[InlineData("true", false)]
	[InlineData(null, false)]
	public void Warn_that_validation_needs_NET_11(string? validationApi, bool expected)
	{
		var result = GenerateMinimalApi("""
			openapi: 3.0.3
			info: { title: Validation, version: 1.0.0 }
			paths:
			  /value:
			    get:
			      operationId: getValue
			      responses:
			        '204': { description: OK }
			""", validationApi == null ? [] : new() { ["compilation.validationApi"] = validationApi });

		var diagnostics = result.Diagnostics.Where(d => d.Id == "DarkPatterns.OpenApiCodegen.CSharp.MinimalApiValidationRequiresNet11Diagnostic").ToArray();
		Assert.Equal(expected, diagnostics.Length == 1);
		Assert.All(diagnostics, d => Assert.EndsWith("minimal-api.yaml", d.Location.FilePath));
	}

	private static GenerationResult GenerateMinimalApi(string yaml, Dictionary<string, string?>? compilationMetadata = null) =>
		new CSharpGenerator().Generate([
			new AdditionalTextInfo(
				Path: Path.Combine(Path.GetTempPath(), "minimal-api.yaml"),
				Contents: yaml,
				Types: ["MinimalApi"],
				Metadata: new Dictionary<string, string?>(compilationMetadata ?? []) { ["Namespace"] = "DPD.Controller" }
			),
		]);

	[Fact]
	public void Generate_for_files_listed_as_OpenApiSchemaMinimalApi()
	{
		const string schemaName = "simple-types.yaml";
		using var reader = new StreamReader(DocumentLoader.GetEmbeddedDocumentStream(new Uri(DocumentLoader.Embedded, schemaName)));
		var document = new AdditionalTextInfo(
			Path: Path.Combine(Path.GetTempPath(), schemaName),
			Contents: reader.ReadToEnd(),
			Types: ["MinimalApi"],
			Metadata: new Dictionary<string, string?> { ["Namespace"] = "Shared", ["DPDMinimalApiNamespace"] = "Endpoints" }
		);

		var result = new CSharpGenerator().Generate([document]);

		Assert.Empty(result.Diagnostics);
		var keys = result.Sources.Select(s => s.Key).ToArray();
		Assert.Contains("Endpoints.IGetDataHandler.cs", keys);
		Assert.Contains("Endpoints.SimpleTypesApiEndpoints.cs", keys);
		Assert.Contains("Shared.GetDataResponse.cs", keys);
		Assert.DoesNotContain(keys, k => k.EndsWith("ControllerBase.cs"));
	}
}
