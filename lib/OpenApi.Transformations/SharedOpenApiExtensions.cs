using System;
using DarkPatterns.Json.Specifications;
using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.Json.Specifications.Keywords;
using System.Text.Json.Nodes;

namespace DarkPatterns.OpenApi.Transformations;

public static class SharedOpenApiExtensions
{
	// TODO: use configuration options instead of hard-coded keyword
	public static bool UseOptionalAsNullable(this JsonSchemaInfo objectSchema, bool useLegacyByDefault = false)
	{
		if (objectSchema.TryGetAnnotation<UnknownKeyword>("x-ps-optional-as-nullable") is UnknownKeyword k
			&& k.Value is JsonValue n && n.TryGetValue<bool>(out var result))
			return result;

		return useLegacyByDefault;
	}

	/// <summary>
	/// The <c>Authorization</c> scheme a client sends this security scheme's credential with, or null for API keys
	/// </summary>
	public static string? ToAuthorizationScheme(this OpenApiSecurityScheme scheme) =>
		scheme.Type switch
		{
			// HTTP authentication schemes are case-insensitive; use the registered capitalization for the common ones
			SecuritySchemeType.Http when string.Equals(scheme.Scheme, "basic", StringComparison.OrdinalIgnoreCase) => "Basic",
			SecuritySchemeType.Http when string.Equals(scheme.Scheme, "bearer", StringComparison.OrdinalIgnoreCase) => "Bearer",
			SecuritySchemeType.Http => scheme.Scheme,
			SecuritySchemeType.OAuth2 or SecuritySchemeType.OpenIdConnect => "Bearer",
			_ => null,
		};
}
