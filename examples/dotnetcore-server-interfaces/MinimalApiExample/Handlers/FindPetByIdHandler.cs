using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.MinimalApiExample.Api;
using Microsoft.AspNetCore.Http;

namespace DarkPatterns.MinimalApiExample.Handlers;

// begin-snippet: minimal-api-other-status-code
public class FindPetByIdHandler(PetStore store) : IFindPetByIdHandler
{
	public async Task<IFindPetByIdHandler.FindPetByIdResult> FindPetById(long id, HttpContext httpContext, CancellationToken cancellationToken) =>
		store.Get(id) is { } pet
			? IFindPetByIdHandler.FindPetByIdResult.Ok(pet)
			// The document doesn't list 404, but its default response covers any status code
			: IFindPetByIdHandler.FindPetByIdResult.OtherStatusCode(StatusCodes.Status404NotFound, new Error(404, $"No pet {id}"));
}
// end-snippet
