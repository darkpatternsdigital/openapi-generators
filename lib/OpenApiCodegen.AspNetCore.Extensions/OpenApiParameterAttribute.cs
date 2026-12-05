using System;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;

/// <summary>
/// Marks a generated Minimal API endpoint parameter that has validation attributes, with its name in the OpenAPI
/// document. On .NET 11, <c>AddOpenApiValidation</c> validates it and reports errors by that name.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class OpenApiParameterAttribute(string name) : Attribute
{
	public string Name { get; } = name;

	/// <summary>An optional form field sent empty is missing, as MVC binds it as null</summary>
	public bool EmptyIsMissing { get; set; }
}

/// <summary>
/// A value bound by generated Minimal API code, such as an optional query parameter, which validation unwraps
/// </summary>
public interface IOpenApiValue
{
	bool HasValue { get; }
	object? Value { get; }
}
