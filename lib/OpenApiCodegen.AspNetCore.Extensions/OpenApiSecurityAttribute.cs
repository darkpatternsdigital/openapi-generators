using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;

/// <summary>
/// Requires an MVC action's request to satisfy any one of the operation's OpenAPI security requirements, as
/// <see cref="OpenApiSecurityRequirement"/> does for Minimal API endpoints. Each generated MVC document derives its
/// own <c>SecurityRequirementsAttribute</c> from it, in its <c>…SecuritySchemes</c> class, and adds that when
/// <c>[Authorize]</c> can't express the requirements: alternatives, or OAuth2 and OpenID Connect scopes.
/// </summary>
/// <remarks>
/// When a requirement succeeds, the action gets the user that requirement authenticated. Otherwise, the request is
/// forbidden if any requirement's policy forbade it, and challenged with every requirement's schemes if not.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public abstract class OpenApiSecurityAttribute : Attribute, IAsyncAuthorizationFilter
{
	private readonly OpenApiSecurityRequirement requirement;

	/// <param name="securityRequirements">The OpenAPI security requirements, as JSON: an array of objects that map each scheme name to its scopes</param>
	/// <param name="scopeClaimTypes">Claim types that list the user's OAuth2 scopes, separated by spaces</param>
	protected OpenApiSecurityAttribute(string securityRequirements, ISet<string> scopeClaimTypes)
	{
		requirement = new(securityRequirements, scopeClaimTypes);
	}

	/// <inheritdoc />
	public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
			return;

		var evaluation = await requirement.EvaluateAsync(context.HttpContext, context.HttpContext.User).ConfigureAwait(false);
		if (!evaluation.Succeeded)
			context.Result = evaluation.Forbidden
				? new ForbidResult([.. evaluation.AuthenticationSchemes])
				: new ChallengeResult([.. evaluation.AuthenticationSchemes]);
	}
}
