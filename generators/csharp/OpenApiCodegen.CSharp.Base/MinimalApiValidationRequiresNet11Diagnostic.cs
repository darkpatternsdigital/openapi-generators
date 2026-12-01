using System.Collections.Generic;
using DarkPatterns.Json.Diagnostics;

namespace DarkPatterns.OpenApiCodegen.CSharp;

/// <summary>
/// A document is listed as <c>OpenApiSchemaMinimalApi</c> in a project below .NET 11, so its endpoints aren't
/// validated: the validation uses the Microsoft.Extensions.Validation APIs of .NET 11.
/// </summary>
public record MinimalApiValidationRequiresNet11Diagnostic(Location Location) : DiagnosticBase(Location)
{
	public override IReadOnlyList<string> GetTextArguments() => [];
}
