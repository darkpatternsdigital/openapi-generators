using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.MinimalApiExample.Api;
using Microsoft.AspNetCore.Http;

namespace DarkPatterns.MinimalApiExample.Handlers;

public class AddPetHandler(PetStore store) : IAddPetHandler
{
	public async Task<IAddPetHandler.AddPetResult> AddPet(NewPet addPetBody, HttpContext httpContext, CancellationToken cancellationToken) =>
		IAddPetHandler.AddPetResult.Ok(store.Add(addPetBody));
}
