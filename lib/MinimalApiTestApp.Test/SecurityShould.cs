using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp.ServerSecurity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

using static Utilities;

/// <summary>
/// Security requirements are enforced as in the MVC output, with the test authentication schemes and policies in
/// TestApp's ServerSecurity/PolicyExtensions.cs, one per security scheme in oas-server-security.yml.
/// </summary>
public class SecurityShould
{
	private static Func<HttpClient, Task<HttpResponseMessage>> Get(string path, params (string Name, string Value)[] headers) =>
		client =>
		{
			var request = new HttpRequestMessage(HttpMethod.Get, path);
			foreach (var (name, value) in headers)
				request.Headers.TryAddWithoutValidation(name, value);
			return client.SendAsync(request);
		};

	private static string BasicCredentials(string user, string password) =>
		"Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));

	[Fact]
	public Task Apply_document_level_security_to_operations_without_their_own() =>
		SendAsync(new Mock<IDocumentLevelApi>(MockBehavior.Strict), Get("/security/document-level"), VerifyResponse(401));

	[Fact]
	public Task Allow_requests_that_satisfy_document_level_security()
	{
		var api = new Mock<IDocumentLevelApi>();
		api.Setup(a => a.GetDocumentLevel()).ReturnsAsync(IDocumentLevelApi.GetDocumentLevelResult.NoContent());
		return SendAsync(api, Get("/security/document-level", ("X-Header-Key", "key")), VerifyResponse(204));
	}

	[Fact]
	public Task Allow_anonymous_requests_when_security_is_empty()
	{
		var api = new Mock<IPublicApi>();
		api.Setup(a => a.GetPublic()).ReturnsAsync(IPublicApi.GetPublicResult.NoContent());
		return SendAsync(api, Get("/security/public"), VerifyResponse(204));
	}

	[Fact]
	public Task Allow_api_keys_in_the_query()
	{
		var api = new Mock<IQueryKeyApi>();
		api.Setup(a => a.GetQueryKey()).ReturnsAsync(IQueryKeyApi.GetQueryKeyResult.NoContent());
		return SendAsync(api, Get("/security/query-key?api_key=key"), VerifyResponse(204));
	}

	[Fact]
	public Task Block_requests_without_the_query_api_key() =>
		SendAsync(new Mock<IQueryKeyApi>(MockBehavior.Strict), Get("/security/query-key"), VerifyResponse(401));

	[Fact]
	public Task Ignore_scopes_on_api_key_schemes()
	{
		var api = new Mock<IApiKeyScopesApi>();
		api.Setup(a => a.GetApiKeyScopes()).ReturnsAsync(IApiKeyScopesApi.GetApiKeyScopesResult.NoContent());
		return SendAsync(api, Get("/security/api-key-scopes?api_key=key"), VerifyResponse(204));
	}

	[Fact]
	public Task Allow_api_keys_in_a_cookie()
	{
		var api = new Mock<ICookieKeyApi>();
		api.Setup(a => a.GetCookieKey()).ReturnsAsync(ICookieKeyApi.GetCookieKeyResult.NoContent());
		return SendAsync(api, Get("/security/cookie-key", ("Cookie", "api_key=key")), VerifyResponse(204));
	}

	[Fact]
	public Task Allow_http_basic_authentication()
	{
		var api = new Mock<IBasicApi>();
		api.Setup(a => a.GetBasic()).ReturnsAsync(IBasicApi.GetBasicResult.NoContent());
		return SendAsync(api, Get("/security/basic", ("Authorization", BasicCredentials("user", "password"))), VerifyResponse(204));
	}

	[Fact]
	public Task Block_requests_without_http_bearer_authentication() =>
		SendAsync(new Mock<IBearerApi>(MockBehavior.Strict), Get("/security/bearer"), VerifyResponse(401));

	[Fact]
	public Task Allow_open_id_connect_authentication()
	{
		var api = new Mock<IOpenIdConnectApi>();
		api.Setup(a => a.GetOpenIdConnect()).ReturnsAsync(IOpenIdConnectApi.GetOpenIdConnectResult.NoContent());
		return SendAsync(api, Get("/security/open-id-connect", ("Authorization", "Bearer scopes:read")), VerifyResponse(204));
	}

	[Fact]
	public Task Allow_oauth2_tokens_with_the_required_scopes()
	{
		var api = new Mock<IOauthScopesApi>();
		api.Setup(a => a.GetOAuthScopes()).ReturnsAsync(IOauthScopesApi.GetOAuthScopesResult.NoContent());
		return SendAsync(api, Get("/security/oauth-scopes", ("Authorization", "Bearer scopes:write")), VerifyResponse(204));
	}

	[Fact]
	public Task Block_oauth2_tokens_without_the_required_scopes() =>
		SendAsync(new Mock<IOauthScopesApi>(MockBehavior.Strict), Get("/security/oauth-scopes", ("Authorization", "Bearer scopes:read")), VerifyResponse(403));

	[Fact]
	public Task Allow_requests_that_satisfy_every_scheme_of_a_requirement()
	{
		var api = new Mock<IAllOfApi>();
		api.Setup(a => a.GetAllOf()).ReturnsAsync(IAllOfApi.GetAllOfResult.NoContent());
		return SendAsync(api, Get("/security/all-of?api_key=key", ("X-Header-Key", "key")), VerifyResponse(204));
	}

	[Fact]
	public Task Block_requests_that_satisfy_only_one_scheme_of_a_requirement() =>
		SendAsync(new Mock<IAllOfApi>(MockBehavior.Strict), Get("/security/all-of?api_key=key"), response =>
		{
			Assert.Contains((int)response.StatusCode, new[] { 401, 403 });
			return Task.CompletedTask;
		});

	[Theory]
	[InlineData("/security/any-of", "X-Header-Key")]
	[InlineData("/security/any-of?api_key=key", null)]
	public Task Allow_requests_that_satisfy_one_of_several_requirements(string path, string? header)
	{
		var api = new Mock<IAnyOfApi>();
		api.Setup(a => a.GetAnyOf()).ReturnsAsync(IAnyOfApi.GetAnyOfResult.NoContent());
		return SendAsync(api, header == null ? Get(path) : Get(path, (header, "key")), VerifyResponse(204));
	}

	[Fact]
	public Task Block_requests_that_satisfy_none_of_several_requirements() =>
		SendAsync(new Mock<IAnyOfApi>(MockBehavior.Strict), Get("/security/any-of"), VerifyResponse(401));

	[Fact]
	public Task Allow_requests_that_satisfy_duplicate_requirements()
	{
		var api = new Mock<IDuplicateRequirementsApi>();
		api.Setup(a => a.GetDuplicateRequirements()).ReturnsAsync(IDuplicateRequirementsApi.GetDuplicateRequirementsResult.NoContent());
		return SendAsync(api, Get("/security/duplicate-requirements?api_key=key"), VerifyResponse(204));
	}

	[Theory]
	[InlineData("scopes:read")]
	[InlineData("scopes:write")]
	public Task Allow_oauth2_tokens_with_any_alternative_scope(string token)
	{
		var api = new Mock<IOauthAlternativesApi>();
		api.Setup(a => a.GetOAuthAlternatives()).ReturnsAsync(IOauthAlternativesApi.GetOAuthAlternativesResult.NoContent());
		return SendAsync(api, Get("/security/oauth-alternatives", ("Authorization", $"Bearer {token}")), VerifyResponse(204));
	}

	[Fact]
	public Task Block_oauth2_tokens_without_any_alternative_scope() =>
		SendAsync(new Mock<IOauthAlternativesApi>(MockBehavior.Strict), Get("/security/oauth-alternatives", ("Authorization", "Bearer scopes:other")), VerifyResponse(403));

	// RequireAuthorization for each scheme every requirement needs, as the MVC output uses [Authorize], so tools that
	// only know ASP.NET Core authorization see it; the generated requirement only when that can't express the
	// requirements (alternatives or OAuth2/OpenID Connect scopes)
	[Theory]
	[InlineData("/security/document-level", new[] { "HeaderKey" }, false)]
	[InlineData("/security/query-key", new[] { "QueryKey" }, false)]
	[InlineData("/security/api-key-scopes", new[] { "QueryKey" }, false)]
	[InlineData("/security/duplicate-requirements", new[] { "QueryKey" }, false)]
	[InlineData("/security/all-of", new[] { "HeaderKey", "QueryKey" }, false)]
	[InlineData("/security/oauth-scopes", new[] { "OAuth" }, true)]
	[InlineData("/security/oauth-alternatives", new[] { "OAuth" }, true)]
	[InlineData("/security/any-of", new string[0], true)]
	public void Require_authorization_for_schemes_every_requirement_needs(string path, string[] policies, bool usesRequirement)
	{
		var metadata = GetEndpointMetadata(path);

		Assert.Equal(policies, metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p != null).Order());
		Assert.Equal(usesRequirement, metadata.GetOrderedMetadata<AuthorizationPolicy>().Any(p => p.Requirements.OfType<DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.OpenApiSecurityRequirement>().Any()));
		Assert.Null(metadata.GetMetadata<IAllowAnonymous>());
	}

	[Fact]
	public void Leave_operations_with_empty_security_open()
	{
		// `security: []` removes the document's requirements
		var metadata = GetEndpointMetadata("/security/public");
		Assert.Empty(metadata.GetOrderedMetadata<IAuthorizeData>());
		Assert.Empty(metadata.GetOrderedMetadata<AuthorizationPolicy>());
	}

	private static EndpointMetadataCollection GetEndpointMetadata(string path)
	{
		using var factory = new WebApplicationFactory<Program>();
		var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;
		return endpoints.OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText == path).Metadata;
	}
}
