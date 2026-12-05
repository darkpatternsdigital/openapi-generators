using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.MinimalApiExample.Api;
using Microsoft.AspNetCore.Http;

namespace DarkPatterns.MinimalApiExample.Handlers;

public class DeletePetHandler(PetStore store) : IDeletePetHandler
{
	public Task<IDeletePetHandler.DeletePetResult> DeletePet(long id, HttpContext httpContext, CancellationToken cancellationToken) =>
		Task.FromResult(store.Remove(id)
			? IDeletePetHandler.DeletePetResult.NoContent()
			: IDeletePetHandler.DeletePetResult.OtherStatusCode(StatusCodes.Status404NotFound, new Error(404, $"No pet {id}")));
}
