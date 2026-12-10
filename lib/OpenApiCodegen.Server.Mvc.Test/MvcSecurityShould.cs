using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.CSharp;

/// <summary>
/// MVC operations whose security requirements need more than [Authorize] use DarkPatterns.OpenApiCodegen.AspNetCore.Extensions
/// </summary>
public class MvcSecurityShould
{
	private const string WithScopes = """
		openapi: 3.0.3
		info: { title: Scopes, version: 1.0.0 }
		components:
		  securitySchemes:
		    OAuth2: { type: oauth2, flows: { implicit: { authorizationUrl: 'https://example.com/auth', scopes: { read: Read } } } }
		paths:
		  /value:
		    get:
		      operationId: getValue
		      security:
		        - OAuth2: [read]
		      responses:
		        '204': { description: OK }
		""";

	private const string AuthorizeOnly = """
		openapi: 3.0.3
		info: { title: Authorize, version: 1.0.0 }
		components:
		  securitySchemes:
		    Key: { type: apiKey, in: header, name: X-Key }
		paths:
		  /value:
		    get:
		      operationId: getValue
		      security:
		        - Key: []
		      responses:
		        '204': { description: OK }
		""";

	[Theory]
	[InlineData(WithScopes, "false", true)]
	[InlineData(WithScopes, "true", false)]
	// As when the generator runs without Roslyn
	[InlineData(WithScopes, null, false)]
	// [Authorize] covers these requirements, so the package isn't used
	[InlineData(AuthorizeOnly, "false", false)]
	public void Report_a_missing_reference_to_AspNetCore_Extensions_once_per_document(string yaml, string? referenced, bool expected)
	{
		var result = new CSharpGenerator().Generate([
			new AdditionalTextInfo(
				Path: Path.Combine(Path.GetTempPath(), "mvc-security.yaml"),
				Contents: yaml,
				Types: ["MvcServer"],
				Metadata: new Dictionary<string, string?>(referenced == null ? [] : new Dictionary<string, string?> { ["compilation.aspNetCoreExtensions"] = referenced }) { ["Namespace"] = "DPD.Controller" }
			),
		]);

		var diagnostics = result.Diagnostics.Where(d => d.Id == "DarkPatterns.OpenApiCodegen.CSharp.IncludeAspNetCoreExtensionsDiagnostic").ToArray();
		Assert.Equal(expected ? 1 : 0, diagnostics.Length);
		Assert.All(diagnostics, d => Assert.EndsWith("mvc-security.yaml", d.Location.FilePath, System.StringComparison.Ordinal));
	}

	[Fact]
	public void Derive_a_document_attribute_from_the_package_filter_for_requirements_Authorize_cannot_express()
	{
		var result = new CSharpGenerator().Generate([
			new AdditionalTextInfo(Path.Combine(Path.GetTempPath(), "mvc-security.yaml"), WithScopes, ["MvcServer"], new Dictionary<string, string?> { ["Namespace"] = "DPD.Controller" }),
		]);

		var controller = result.Sources.Single(s => s.Key.EndsWith("ControllerBase.cs", System.StringComparison.Ordinal)).SourceText;
		Assert.Contains("SecuritySchemes.SecurityRequirementsAttribute(", controller, System.StringComparison.Ordinal);
		var securitySchemes = result.Sources.Single(s => s.Key.EndsWith("SecuritySchemes.cs", System.StringComparison.Ordinal)).SourceText;
		Assert.Contains("class SecurityRequirementsAttribute : global::DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.OpenApiSecurityAttribute", securitySchemes, System.StringComparison.Ordinal);
	}
}
