using System.Linq;
using DarkPatterns.OpenApiCodegen.CSharp.MvcServer.Templates;
using DarkPatterns.OpenApiCodegen.Handlebars.Templates;

namespace DarkPatterns.OpenApiCodegen.CSharp.MinimalApi.Templates;

/// <summary>One operation's handler interface, with its result type</summary>
public record MinimalApiHandlerTemplate(
	PartialHeader Header,

	string PackageName,
	string InterfaceName,

	// The same operation as the MVC output
	ControllerOperation Operation
);

/// <summary>The document's methods that map every operation's route and check that every handler is registered</summary>
public record MinimalApiEndpointsTemplate(
	PartialHeader Header,

	string PackageName,
	string EndpointsClassName,
	string MapMethodName,
	string RequireMethodName,

	// The same operations as the MVC output
	ControllerOperation[] Operations
)
{
	public bool HasBase64Params => Operations.Any(o => o.RequestBodies.Any(b => b.AllParams.Any(p => p.IsBase64)));
	public bool HasEnumParams => Operations.Any(o => o.RequestBodies.Any(b => b.AllParams.Any(p => p.EnumType != null)));
}
