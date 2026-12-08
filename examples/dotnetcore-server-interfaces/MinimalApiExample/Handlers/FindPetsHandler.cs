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
	public async Task<IFindPetsHandler.FindPetsResult> FindPets(IOptional<IEnumerable<string>>? tags, IOptional<int>? limit, HttpContext httpContext, CancellationToken cancellationToken)
	{
		var pets = store.Find(tags?.Value ?? [], limit?.Value ?? int.MaxValue);
		return IFindPetsHandler.Ok(pets);
	}
}
// end-snippet
