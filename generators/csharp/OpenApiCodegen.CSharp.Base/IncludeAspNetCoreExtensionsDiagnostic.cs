using System.Collections.Generic;
using DarkPatterns.Json.Diagnostics;

namespace DarkPatterns.OpenApiCodegen.CSharp;

/// <summary>
/// A document is listed as <c>OpenApiSchemaMinimalApi</c>, but the project doesn't reference
/// DarkPatterns.OpenApiCodegen.AspNetCore.Extensions, which the generated endpoints use.
/// </summary>
public record IncludeAspNetCoreExtensionsDiagnostic(Location Location) : DiagnosticBase(Location)
{
	public override IReadOnlyList<string> GetTextArguments() => [];
}
