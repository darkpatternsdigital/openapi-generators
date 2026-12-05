using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.MinimalApiExample.Api;
using Microsoft.AspNetCore.Http;

namespace DarkPatterns.MinimalApiExample.Handlers;

public class AddPetHandler(PetStore store) : IAddPetHandler
{
	public Task<IAddPetHandler.AddPetResult> AddPet(NewPet addPetBody, HttpContext httpContext, CancellationToken cancellationToken) =>
		Task.FromResult(IAddPetHandler.AddPetResult.Ok(store.Add(addPetBody)));
}
