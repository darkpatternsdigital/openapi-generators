using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.OpenApi.Transformations;
using System;
using System.Collections.Generic;
using System.Linq;
using DarkPatterns.OpenApiCodegen.Handlebars;
using DarkPatterns.OpenApi.CSharp;
using DarkPatterns.OpenApiCodegen.CSharp.MvcServer;
using DarkPatterns.OpenApiCodegen.CSharp.MvcServer.Templates;
using DarkPatterns.Json.Diagnostics;

namespace DarkPatterns.OpenApiCodegen.CSharp.MinimalApi;

/// <summary>A handler interface for each operation, and one method that maps the document's routes</summary>
public class CSharpMinimalApiTransformer(TransformSettings settings, OpenApiDocument document, CSharpServerSchemaOptions options, HandlebarsFactory handlebarsFactory) : ISourceProvider
{
	public SourcesResult GetSources()
	{
		var diagnostic = new OpenApiTransformDiagnostic();
		var baseNamespace = options.DefaultNamespace;
		var documentName = CSharpNaming.ToClassName(document.Info.Title, options.ReservedIdentifiers());
		var apiName = documentName.EndsWith("Api", StringComparison.Ordinal) ? documentName : documentName + "Api";
		var endpointsClassName = apiName + "Endpoints";

		var operations = new List<ControllerOperation>();
		var visitor = new ControllerOperationVisitor(settings.SchemaRegistry, options, controllerClassName: endpointsClassName, documentSecurityRequirements: document.SecurityRequirements, securitySchemes: document.SecuritySchemes, toSourceReference: settings.ToSourceReference, operationNameScope: null, reservedParameterNames: ["httpContext", "cancellationToken"]);
		foreach (var (path, method, operation) in new OperationSourceTransformer(settings.SchemaRegistry.DocumentRegistry, document, NoOperationTransformer.Instance).GetOperations(diagnostic))
		{
			try
			{
				visitor.Visit(operation, method, new ControllerOperationVisitor.Argument(diagnostic, operations.Add, CurrentPath: path));
			}
			catch (Exception ex)
			{
				diagnostic.Diagnostics.AddRange(ex.ToDiagnostics(settings.SchemaRegistry.DocumentRegistry, operation.Metadata));
			}
		}

		var handlers = from operation in operations
					   let interfaceName = HandlerInterfaceName(operation)
					   select new SourceEntry(
						   Key: $"{baseNamespace}.{interfaceName}.cs",
						   SourceText: handlebarsFactory.Handlebars.ProcessMinimalApiHandler(new Templates.MinimalApiHandlerTemplate(
							   Header: settings.Header(document.Id),
							   PackageName: baseNamespace,
							   InterfaceName: interfaceName,
							   Operation: operation
						   ))
					   );
		var endpoints = operations is []
			? []
			: new[]
			{
				new SourceEntry(
					Key: $"{baseNamespace}.{endpointsClassName}.cs",
					SourceText: handlebarsFactory.Handlebars.ProcessMinimalApiEndpoints(new Templates.MinimalApiEndpointsTemplate(
						Header: settings.Header(document.Id),
						PackageName: baseNamespace,
						EndpointsClassName: endpointsClassName,
						MapMethodName: "Map" + apiName,
						RequireMethodName: $"Require{apiName}Handlers",
						SecurityAttribute: options.SecurityAttribute,
						Operations: [.. operations]
					))
				),
			};

		return new SourcesResult([.. handlers, .. endpoints], [.. diagnostic.Diagnostics]);
	}

	// Matches the template, which names each endpoint's handler interface the same way
	private static string HandlerInterfaceName(ControllerOperation operation) => $"I{operation.Name}Handler";

	// Only the operations are needed from OperationSourceTransformer; each one's source is rendered here
	private sealed class NoOperationTransformer : IOpenApiOperationTransformer
	{
		public static readonly NoOperationTransformer Instance = new();

		public SourceEntry TransformOperation(OpenApiPath path, string method, OpenApiOperation operation, OpenApiTransformDiagnostic diagnostic) =>
			throw new NotSupportedException();
	}
}
