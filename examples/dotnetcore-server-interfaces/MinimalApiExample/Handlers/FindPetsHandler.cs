using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.MinimalApiExample.Api;
using DarkPatterns.OpenApiCodegen.Json.Extensions;
using Microsoft.AspNetCore.Http;

namespace DarkPatterns.MinimalApiExample.Handlers;

// begin-snippet: minimal-api-handler
public class FindPetsHandler(PetStore store) : IFindPetsHandler
{
	public Task<IFindPetsHandler.FindPetsResult> FindPets(IOptional<IEnumerable<string>>? tags, IOptional<int>? limit, HttpContext httpContext, CancellationToken cancellationToken)
	{
		var pets = store.Find(tags?.Value ?? [], limit is { Value: var max } ? max : int.MaxValue);
		return Task.FromResult(IFindPetsHandler.FindPetsResult.Ok(pets));
	}
}
// end-snippet
