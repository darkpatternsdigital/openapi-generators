using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;

/// <summary>
/// Requires an MVC action's request to satisfy any one of the operation's OpenAPI security requirements, as
/// <see cref="OpenApiSecurityRequirement"/> does for Minimal API endpoints. Generated MVC controllers add it when
/// <c>[Authorize]</c> can't express the requirements: alternatives, or OAuth2 and OpenID Connect scopes.
/// </summary>
/// <remarks>
/// When a requirement succeeds, the action gets the user that requirement authenticated. Otherwise, the request is
/// forbidden if any requirement's policy forbade it, and challenged with every requirement's schemes if not.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class OpenApiSecurityAttribute(string securityRequirements) : Attribute, IAsyncAuthorizationFilter
{
	private readonly OpenApiSecurityRequirement requirement = new(securityRequirements);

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
