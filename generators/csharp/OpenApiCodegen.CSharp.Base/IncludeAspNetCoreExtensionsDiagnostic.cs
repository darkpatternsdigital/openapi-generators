using System.Collections.Generic;
using DarkPatterns.Json.Diagnostics;

namespace DarkPatterns.OpenApiCodegen.CSharp;

/// <summary>
/// The project doesn't reference DarkPatterns.OpenApiCodegen.AspNetCore.Extensions, but a document's generated code uses
/// it: a Minimal API document, or an MVC document whose security requirements need its <c>SecurityRequirementsAttribute</c>.
/// </summary>
public record IncludeAspNetCoreExtensionsDiagnostic(Location Location) : DiagnosticBase(Location)
{
	public override IReadOnlyList<string> GetTextArguments() => [];
}
