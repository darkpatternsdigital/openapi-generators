using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

/// <summary>
/// The security requirement in DarkPatterns.OpenApiCodegen.AspNetCore.Extensions, with authentication schemes that
/// read an X-{Scheme} header. Scheme B is the default.
/// </summary>
public class OpenApiSecurityRequirementShould
{
	private static readonly HashSet<string> ScopeClaimTypes = ["scope"];

	[Theory]
	[InlineData("x-scopes", 200)]
	[InlineData("scope", 403)]
	public async Task Read_scopes_from_the_claim_types_it_was_given(string scopeClaimType, int expected)
	{
		// The X-A header's value is also an x-scopes claim
		await using var app = await StartAsync("""[{"A":["read"]}]""", new HashSet<string> { scopeClaimType });

		using var response = await app.GetTestClient().SendAsync(Request(("X-A", "read")));

		Assert.Equal(expected, (int)response.StatusCode);
	}

	[Theory]
	[InlineData("X-A")]
	[InlineData("X-B")]
	public async Task Allow_an_alternative_whose_policy_uses_the_default_scheme(string header)
	{
		// "Default" has no authentication schemes, so it checks the user the default scheme authenticated; the failed
		// "A" alternative must not leave it anonymous
		await using var app = await StartAsync("""[{"A":[]},{"Default":[]}]""");

		using var response = await app.GetTestClient().SendAsync(Request((header, "user")));

		Assert.Equal(200, (int)response.StatusCode);
	}

	[Fact]
	public async Task Block_requests_that_satisfy_no_alternative()
	{
		await using var app = await StartAsync("""[{"A":[]},{"Default":[]}]""");

		using var response = await app.GetTestClient().SendAsync(Request());

		Assert.Equal(401, (int)response.StatusCode);
	}

	[Fact]
	public async Task Leave_the_endpoint_the_user_of_every_scheme()
	{
		await using var app = await StartAsync("""[{"A":[]},{"B":[]}]""");

		using var response = await app.GetTestClient().SendAsync(Request(("X-A", "user"), ("X-B", "user")));

		Assert.Equal("A,B", await response.Content.ReadAsStringAsync());
	}

	[Fact]
	public async Task Explain_that_it_needs_the_HttpContext_as_the_authorization_resource()
	{
		var requirement = new OpenApiSecurityRequirement("""[{"A":[]}]""", ScopeClaimTypes);
		var context = new AuthorizationHandlerContext([requirement], new ClaimsPrincipal(), resource: new object());

		var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => requirement.HandleAsync(context));
		Assert.Contains("HttpContext", ex.Message);
	}

	[Fact]
	public async Task Map_endpoints_with_a_scoped_policy_provider()
	{
		// Only mapping: ASP.NET Core's authorization middleware itself resolves the policy provider from the root services
		var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
		builder.WebHost.UseTestServer();
		builder.Host.UseDefaultServiceProvider(options => options.ValidateScopes = true);
		builder.Logging.ClearProviders();
		builder.Services.AddAuthorizationBuilder().AddPolicy("A", policy => policy.AddAuthenticationSchemes("A").RequireAuthenticatedUser());
		builder.Services.AddScoped<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>();
		await using var app = builder.Build();

		app.MapGet("/", () => "ok").RequireOpenApiSecurity(app.Services, """[{"A":[]}]""", ScopeClaimTypes);
	}

	[Fact]
	public async Task Explain_that_it_needs_the_policy_evaluator_when_mapping_endpoints()
	{
		var builder = WebApplication.CreateBuilder();
		builder.WebHost.UseTestServer();
		builder.Logging.ClearProviders();
		builder.Services.AddAuthorizationCore(options => options.AddPolicy("A", policy => policy.RequireAuthenticatedUser()));
		await using var app = builder.Build();

		var ex = Assert.Throws<InvalidOperationException>(() => app.MapGet("/", () => "ok").RequireOpenApiSecurity(app.Services, """[{"A":[]}]""", ScopeClaimTypes));
		Assert.Contains("AddAuthorization", ex.Message);
	}

	private static HttpRequestMessage Request(params (string Name, string Value)[] headers)
	{
		var request = new HttpRequestMessage(HttpMethod.Get, "/");
		foreach (var (name, value) in headers)
			request.Headers.Add(name, value);
		return request;
	}

	private static async Task<WebApplication> StartAsync(string securityRequirements, ISet<string>? scopeClaimTypes = null)
	{
		var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
		builder.WebHost.UseTestServer();
		builder.Host.UseDefaultServiceProvider(options => options.ValidateScopes = true);
		builder.Logging.ClearProviders();
		builder.Services.AddAuthentication("B")
			.AddScheme<AuthenticationSchemeOptions, HeaderHandler>("A", null)
			.AddScheme<AuthenticationSchemeOptions, HeaderHandler>("B", null);
		builder.Services.AddAuthorizationBuilder()
			.AddPolicy("A", policy => policy.AddAuthenticationSchemes("A").RequireAuthenticatedUser())
			.AddPolicy("B", policy => policy.AddAuthenticationSchemes("B").RequireAuthenticatedUser())
			.AddPolicy("Default", policy => policy.RequireAuthenticatedUser());
		var app = builder.Build();
		app.MapGet("/", (HttpContext context) => string.Join(",", context.User.Identities.Where(i => i.IsAuthenticated).Select(i => i.AuthenticationType).Order()))
			.RequireOpenApiSecurity(app.Services, securityRequirements, scopeClaimTypes ?? ScopeClaimTypes);
		await app.StartAsync();
		return app;
	}

	private sealed class HeaderHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
		: AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
	{
		protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
			Task.FromResult(Request.Headers.TryGetValue("X-" + Scheme.Name, out var value)
				? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, value!), new Claim("x-scopes", value!)], Scheme.Name)), Scheme.Name))
				: AuthenticateResult.NoResult());
	}
}
