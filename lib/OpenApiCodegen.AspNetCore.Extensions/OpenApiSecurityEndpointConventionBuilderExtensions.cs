using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;

public static class OpenApiSecurityEndpointConventionBuilderExtensions
{
	/// <summary>
	/// Requires requests to the endpoint to satisfy any one of the OpenAPI security requirements, with an
	/// <see cref="OpenApiSecurityRequirement"/>. Its policy uses the authentication schemes of the policies the
	/// requirements name (and the default scheme, for policies without their own), so a request that fails is
	/// challenged or forbidden by those schemes.
	/// </summary>
	/// <param name="services">The application's services, which provide the authorization policies</param>
	/// <param name="securityRequirements">The OpenAPI security requirements, as JSON: an array of objects that map each scheme name to its scopes</param>
	/// <param name="scopeClaimTypes">Claim types that list the user's OAuth2 scopes, separated by spaces</param>
	public static TBuilder RequireOpenApiSecurity<TBuilder>(this TBuilder builder, IServiceProvider services, string securityRequirements, ISet<string> scopeClaimTypes)
		where TBuilder : IEndpointConventionBuilder
	{
		ArgumentNullException.ThrowIfNull(builder);
		ArgumentNullException.ThrowIfNull(services);
		var requirement = new OpenApiSecurityRequirement(securityRequirements, scopeClaimTypes);

		// Policy providers may be scoped
		using var scope = services.CreateScope();
		var policyProvider = scope.ServiceProvider.GetService<IAuthorizationPolicyProvider>();
		if (policyProvider == null || scope.ServiceProvider.GetService<IPolicyEvaluator>() == null)
			throw new InvalidOperationException("Call AddAuthorization on the services to map endpoints with OpenAPI security requirements.");

		var policyBuilder = new AuthorizationPolicyBuilder();
		var usesDefaultScheme = false;
		foreach (var scheme in requirement.Requirements.SelectMany(schemes => schemes).Select(scheme => scheme.Key).Distinct())
		{
			// Routes are mapped once, at startup
			var policy = OpenApiSecurityRequirement.GetPolicyAsync(policyProvider, scheme).GetAwaiter().GetResult();
			policyBuilder.AddAuthenticationSchemes([.. policy.AuthenticationSchemes]);
			usesDefaultScheme |= policy.AuthenticationSchemes.Count == 0;
		}
		// The policy's schemes replace the user the default scheme authenticated, which a policy without schemes checks
		if (usesDefaultScheme && policyBuilder.AuthenticationSchemes.Count > 0
			&& scope.ServiceProvider.GetService<IAuthenticationSchemeProvider>()?.GetDefaultAuthenticateSchemeAsync().GetAwaiter().GetResult() is { } defaultScheme)
			policyBuilder.AddAuthenticationSchemes(defaultScheme.Name);
		policyBuilder.AddRequirements(requirement);
		return builder.RequireAuthorization(policyBuilder.Build());
	}
}
