using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;

/// <summary>
/// Requires a request to satisfy any one of an operation's OpenAPI security requirements. A requirement is satisfied
/// when the authorization policy named for each of its schemes succeeds and the user has each of its scopes.
/// </summary>
/// <remarks>
/// It is its own <see cref="AuthorizationHandler{TRequirement}"/>, so ASP.NET Core runs it without registering a
/// handler. Generated Minimal API endpoints add it with
/// <see cref="OpenApiSecurityEndpointConventionBuilderExtensions.RequireOpenApiSecurity"/>, so the authorization
/// middleware checks it before the request is bound.
/// </remarks>
public sealed class OpenApiSecurityRequirement : AuthorizationHandler<OpenApiSecurityRequirement>, IAuthorizationRequirement
{
	/// <param name="securityRequirements">The OpenAPI security requirements, as JSON: an array of objects that map each scheme name to its scopes</param>
	/// <param name="scopeClaimTypes">Claim types that list the user's OAuth2 scopes, separated by spaces. Generated code passes the document's <c>ScopeClaimTypes</c>, so claim types added to it later still apply.</param>
	public OpenApiSecurityRequirement(string securityRequirements, ISet<string> scopeClaimTypes)
	{
		ArgumentNullException.ThrowIfNull(scopeClaimTypes);
		ScopeClaimTypes = scopeClaimTypes;
		using var document = JsonDocument.Parse(securityRequirements);
		Requirements = [
			.. from requirement in document.RootElement.EnumerateArray()
			   select (IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>)[
				   .. from scheme in requirement.EnumerateObject()
					  select new KeyValuePair<string, IReadOnlyList<string>>(scheme.Name, [.. scheme.Value.EnumerateArray().Select(scope => scope.GetString()!)])
			   ]
		];
	}

	/// <summary>The alternatives, each listing its scheme names and their scopes</summary>
	public IReadOnlyList<IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>> Requirements { get; }

	/// <summary>Claim types that list the user's OAuth2 scopes, separated by spaces</summary>
	public ISet<string> ScopeClaimTypes { get; }

	/// <inheritdoc />
	protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OpenApiSecurityRequirement requirement)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(requirement);
		var httpContext = context.Resource as HttpContext
			?? throw new InvalidOperationException($"{nameof(OpenApiSecurityRequirement)} needs the HttpContext as the authorization resource, which the authorization middleware passes unless the SuppressUseHttpContextAsAuthorizationResource switch is set.");

		// Authenticating each alternative replaces the request's user, so each starts from, and the endpoint gets, the
		// user the authorization middleware authenticated with every scheme
		var user = httpContext.User;
		try
		{
			if ((await requirement.EvaluateAsync(httpContext, user).ConfigureAwait(false)).Succeeded)
				context.Succeed(requirement);
		}
		finally
		{
			httpContext.User = user;
		}
	}

	/// <summary>
	/// Tries each alternative in turn, each starting from <paramref name="user"/>. When one succeeds,
	/// <see cref="HttpContext.User"/> is left as that alternative authenticated it.
	/// </summary>
	internal async Task<SecurityEvaluation> EvaluateAsync(HttpContext httpContext, ClaimsPrincipal user)
	{
		var policyProvider = httpContext.RequestServices.GetRequiredService<IAuthorizationPolicyProvider>();
		var policyEvaluator = httpContext.RequestServices.GetRequiredService<IPolicyEvaluator>();
		var authenticationSchemes = new List<string>();
		var forbidden = false;
		foreach (var requirement in Requirements)
		{
			// An empty requirement allows anonymous requests, with the user from before any alternative
			if (requirement.Count == 0)
			{
				httpContext.User = user;
				return new(true, false, authenticationSchemes);
			}

			httpContext.User = user;

			var builder = new AuthorizationPolicyBuilder();
			foreach (var (scheme, scopes) in requirement)
			{
				builder.Combine(await GetPolicyAsync(policyProvider, scheme).ConfigureAwait(false));
				if (scopes.Count > 0)
					builder.RequireAssertion(authorization => HasScopes(authorization.User, scopes));
			}
			var policy = builder.Build();
			authenticationSchemes.AddRange([.. policy.AuthenticationSchemes.Except(authenticationSchemes)]);

			var authenticateResult = await policyEvaluator.AuthenticateAsync(policy, httpContext).ConfigureAwait(false);
			var authorizeResult = await policyEvaluator.AuthorizeAsync(policy, authenticateResult, httpContext, httpContext).ConfigureAwait(false);
			if (authorizeResult.Succeeded)
				return new(true, false, authenticationSchemes);
			forbidden |= authorizeResult.Forbidden;
		}
		return new(false, forbidden, authenticationSchemes);
	}

	internal static async Task<AuthorizationPolicy> GetPolicyAsync(IAuthorizationPolicyProvider policyProvider, string scheme) =>
		await policyProvider.GetPolicyAsync(scheme).ConfigureAwait(false)
			?? throw new InvalidOperationException($"The AuthorizationPolicy named: '{scheme}' was not found.");

	private bool HasScopes(ClaimsPrincipal user, IReadOnlyList<string> scopes)
	{
		var granted = new HashSet<string>(
			from claim in user.Claims
			where ScopeClaimTypes.Contains(claim.Type)
			from scope in claim.Value.Split(' ')
			select scope);
		return scopes.All(granted.Contains);
	}
}

/// <summary>Whether a request satisfied the security requirements; otherwise, whether to forbid or challenge it, and with which schemes</summary>
internal sealed record SecurityEvaluation(bool Succeeded, bool Forbidden, IReadOnlyList<string> AuthenticationSchemes);
