using DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

var builder = WebApplication.CreateBuilder(args);
// So tests can check the response metadata that OpenAPI documents are built from
builder.Services.AddEndpointsApiExplorer();
// The test authentication schemes and policies for oas-server-security.yml, shared with TestApp
builder.Services.AddAuthentication().AddServerSecurityPolicies();
builder.Services.AddAuthorizationBuilder().AddServerSecurityPolicies();
#if NET11_0_OR_GREATER
// Validates requests against their schemas; .NET 10 has no validation for the Minimal API output
builder.Services.AddOpenApiValidation();
#endif
var app = builder.Build();
app.MapTestApis();
app.Run();

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp
{
	public static class TestApis
	{
		// Each handler interface is resolved per request, so tests register their own implementations
		public static void MapTestApis(this IEndpointRouteBuilder endpoints)
		{
			Enum.RockPaperScissorsApiEndpoints.MapRockPaperScissorsApi(endpoints);
			Headers.HeadersSampleApiEndpoints.MapHeadersSampleApi(endpoints);
			HttpMethods.HttpMethodsApiEndpoints.MapHttpMethodsApi(endpoints);
			HttpTrace.HttpTraceApiEndpoints.MapHttpTraceApi(endpoints);
			// Form endpoints need antiforgery, which the generated code leaves to the app
			Form.FormSampleApiEndpoints.MapFormSampleApi(endpoints).DisableAntiforgery();
			ValidationOptional.OptionalValidationApiEndpoints.MapOptionalValidationApi(endpoints).DisableAntiforgery();
			CookieParameters.CookieParametersApiEndpoints.MapCookieParametersApi(endpoints);
			RequestBodies.RequestBodiesApiEndpoints.MapRequestBodiesApi(endpoints).DisableAntiforgery();
			FormAndCookieTypes.FormCookieQueryAndHeaderTypesApiEndpoints.MapFormCookieQueryAndHeaderTypesApi(endpoints).DisableAntiforgery();
			Validation.ValidationApiEndpoints.MapValidationApi(endpoints);
			ValidationMinMax.MinMaxValidationApiEndpoints.MapMinMaxValidationApi(endpoints);
			ServerSecurity.ServerSecurityApiEndpoints.MapServerSecurityApi(endpoints);
			OneOf.OneOfExampleApiEndpoints.MapOneOfExampleApi(endpoints);
			PathLevelParameters.PathLevelParametersApiEndpoints.MapPathLevelParametersApi(endpoints);
			ResponseMediaTypes.ResponseMediaTypesApiEndpoints.MapResponseMediaTypesApi(endpoints);
			Responses.ResponsesApiEndpoints.MapResponsesApi(endpoints);
		}
	}
}

public partial class Program { }
