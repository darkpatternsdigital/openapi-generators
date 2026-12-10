using System;
using DarkPatterns.OpenApi.Transformations;
using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.OpenApiCodegen.Handlebars;
using DarkPatterns.Json.Documents;
using DarkPatterns.Json.Diagnostics;

namespace DarkPatterns.OpenApiCodegen.CSharp.MvcServer;

public class PathControllerTransformerFactory(TransformSettings settings)
{
	public ISourceProvider Build(ParseResult<OpenApiDocument> parseResult, CSharpServerSchemaOptions options, bool reportMissingAspNetCoreExtensions = false)
	{
		if (parseResult.Result is not { } document) return new DiagnosticOnlySourceProvider(parseResult.Diagnostics);
		var handlebarsFactory = new HandlebarsFactory(ControllerHandlebarsTemplateProcess.CreateHandlebars);
		var controllerTransformer = new CSharpControllerTransformer(settings, document, options, handlebarsFactory);

		var operationGrouping =
			new PathControllerSourceTransformer(settings.SchemaRegistry, document, controllerTransformer, (operation, path) =>
			{
				var key = $"x-{options.Extensions.ControllerName}";
				return operation.Extensions.TryGetValue(key, out var opOverride) ? opOverride?.GetValue<string>()
					: path.Extensions.TryGetValue(key, out var pathOverride) ? pathOverride?.GetValue<string>()
					: null;
			});

		var result = new CompositeOpenApiSourceProvider([
			new DiagnosticOnlySourceProvider(parseResult.Diagnostics),
			operationGrouping,
			new DotNetMvcAddServicesHelperTransformer(controllerTransformer, operationGrouping),
			// After the controllers, which record whether to generate SecurityRequirementsAttribute
			new DotNetMvcSecurityPoliciesTransformer(controllerTransformer, document),
			.. (reportMissingAspNetCoreExtensions
				// After the controllers, which record whether they use the package
				? (ISourceProvider[])[new MissingAspNetCoreExtensionsProvider(controllerTransformer, () => settings.SchemaRegistry.DocumentRegistry.ResolveLocation(document.Metadata))]
				: []),
		]);

		return new SafeSourceProvider(result, (ex) =>
		{
			if (parseResult.Diagnostics is not [])
			{
				// Assume that the parser errors caused the exception.
				return new(
					[],
					parseResult.Diagnostics
				);
			}
			return new(
				[],
				[.. ex.ToDiagnostics(settings.SchemaRegistry.DocumentRegistry, document.Metadata)]
			);
		});
	}
}

/// <summary>Reports DPDAPI006 once for the document when its controllers use the package and the project doesn't reference it</summary>
internal sealed class MissingAspNetCoreExtensionsProvider(CSharpControllerTransformer controllerTransformer, Func<Location> location) : ISourceProvider
{
	public SourcesResult GetSources() =>
		new([], controllerTransformer.UsesAspNetCoreExtensions ? [new IncludeAspNetCoreExtensionsDiagnostic(location())] : []);
}
