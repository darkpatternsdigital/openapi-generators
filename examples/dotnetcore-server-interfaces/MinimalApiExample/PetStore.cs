using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DarkPatterns.MinimalApiExample.Api;

namespace DarkPatterns.MinimalApiExample;

/// <summary>Keeps pets in memory, for the example</summary>
public class PetStore
{
	private readonly ConcurrentDictionary<long, Pet> pets = new();
	private long lastId;

	public IEnumerable<Pet> Find(IEnumerable<string> tags, int limit) =>
		pets.Values
			.Where(pet => !tags.Any() || (pet.Tag is { Value: { } tag } && tags.Contains(tag)))
			.Take(limit)
			.ToArray();

	public Pet Add(NewPet newPet)
	{
		var pet = new Pet(newPet.Name, newPet.Tag, Interlocked.Increment(ref lastId));
		pets[pet.Id] = pet;
		return pet;
	}

	public Pet? Get(long id) => pets.TryGetValue(id, out var pet) ? pet : null;

	public bool Remove(long id) => pets.TryRemove(id, out _);
}
