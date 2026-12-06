using System.Collections.Generic;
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
)
{
	// A status code response's body converts implicitly to the result when no other status code response has a body of
	// that type and it has no headers to set. C# doesn't allow conversions from interfaces or object.
	public IEnumerable<OperationResponseContentOption> ImplicitConversions
	{
		get
		{
			var bodies = (from response in Operation.Responses.StatusResponse.Values
						  from content in response.Content
						  where content.DataType != null
						  select (response, content)).ToArray();
			return from body in bodies
				   where body.response.Headers.Length == 0 && CanConvertFrom(body.content.DataType!)
				   where bodies.Count(other => SameType(other.content.DataType!, body.content.DataType!)) == 1
				   select body.content;
		}
	}

	private static bool SameType(string left, string right) => left.TrimEnd('?') == right.TrimEnd('?');

	private static bool CanConvertFrom(string dataType)
	{
		var type = dataType.TrimEnd('?');
		if (type is "object" or "dynamic")
			return false;
		var name = type.Split('<')[0];
		name = name[(name.LastIndexOfAny(['.', ':']) + 1)..];
		// Generated collections are interfaces, such as IEnumerable<T>
		return !(name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]));
	}
}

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
