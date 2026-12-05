using System.Linq;
using DarkPatterns.OpenApiCodegen.CSharp.MvcServer.Templates;
using DarkPatterns.OpenApiCodegen.Handlebars.Templates;

namespace DarkPatterns.OpenApiCodegen.CSharp.MinimalApi.Templates;

/// <summary>
/// Either one operation's handler interface (<see cref="InterfaceName"/>), or the document's method that maps every
/// operation's route (<see cref="EndpointsClassName"/>)
/// </summary>
public record MinimalApiTemplate(
	PartialHeader Header,

	string PackageName,
	string? InterfaceName,
	string? EndpointsClassName,
	string? MapMethodName,
	string? RequireMethodName,

	// The same operations as the MVC output
	ControllerOperation[] Operations
)
{
	public bool HasBase64Params => Operations.Any(o => o.RequestBodies.Any(b => b.AllParams.Any(p => p.IsBase64)));
	public bool HasEnumParams => Operations.Any(o => o.RequestBodies.Any(b => b.AllParams.Any(p => p.EnumType != null)));
}
