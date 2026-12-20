using DarkPatterns.OpenApi.Transformations;
using System;
using System.Collections.Generic;
using System.Linq;
using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.Json.Specifications;
using DarkPatterns.Json.Documents;
using DarkPatterns.OpenApiCodegen.Handlebars;
using DarkPatterns.OpenApiCodegen.CSharp.Client.Templates;
using DarkPatterns.OpenApi.CSharp;

namespace DarkPatterns.OpenApiCodegen.CSharp.Client;

public class CSharpClientTransformer(TransformSettings settings, OpenApiDocument document, CSharpSchemaOptions options, HandlebarsFactory handlebarsFactory) : ISourceProvider
{
	private string? CredentialsClassName =>
		options.ClientSecurity && document.SecuritySchemes.Count > 0
			? CSharpNaming.ToClassName(document.Info.Title + " credentials", options.ReservedIdentifiers())
			: null;

	public SourceEntry TransformOperations(OpenApiTransformDiagnostic diagnostic)
	{
		foreach (var schema in document.GetNestedNodes(recursive: true).OfType<JsonSchema>())
			settings.SchemaRegistry.EnsureSchemaRegistered(schema);
		var baseNamespace = options.DefaultNamespace;

		var className = CSharpNaming.ToClassName("operations", options.ReservedIdentifiers());

		var resultOperations = new List<Operation>();
		var visitor = new OperationVisitor(settings.SchemaRegistry, options, controllerClassName: className, toSourceReference: settings.ToSourceReference, documentSecurityRequirements: document.SecurityRequirements);
		visitor.Visit(document, new OperationVisitor.Argument(diagnostic, resultOperations.Add));

		resultOperations = (from operation in resultOperations
							select operation with { Path = operation.Path.Substring(1) }).ToList();

		var template = new FullTemplate(
			Header: settings.Header(document.Id),

			PackageName: baseNamespace,
			ClassName: className,
			CredentialsClassName: CredentialsClassName,
			IncludeSecurityRequirements: options.ClientSecurity && resultOperations.Any(operation => operation.SecurityRequirements.Length > 0),

			Operations: resultOperations.ToArray()
		);

		var entry = handlebarsFactory.Handlebars.ProcessController(template);
		return new SourceEntry(
			Key: $"{baseNamespace}.{className}.cs",
			SourceText: entry
		);
	}

	public SourceEntry? TransformCredentials()
	{
		if (CredentialsClassName is not { } className)
			return null;
		var baseNamespace = options.DefaultNamespace;
		var propertyReservedIdentifiers = options.ReservedIdentifiers(className, "SecurityRequirementsKey");

		var template = new CredentialsTemplate(
			Header: settings.Header(document.Id),

			PackageName: baseNamespace,
			ClassName: className,
			ExtensionsClassName: CSharpNaming.ToClassName(document.Info.Title + " credentials extensions", options.ReservedIdentifiers()),
			MethodName: CSharpNaming.ToMethodName("with " + document.Info.Title + " credentials", options.ReservedIdentifiers()),

			Schemes: [.. from entry in document.SecuritySchemes
						 let scheme = entry.Value
						 select new CredentialScheme(
							 SchemeName: entry.Key,
							 PropertyName: CSharpNaming.ToPropertyName(entry.Key, propertyReservedIdentifiers),
							 Description: scheme.Description,
							 ParameterName: scheme.Type == SecuritySchemeType.ApiKey ? scheme.Name : null,
							 IsHeader: scheme is { Type: SecuritySchemeType.ApiKey, In: ApiKeyLocation.Header },
							 IsQuery: scheme is { Type: SecuritySchemeType.ApiKey, In: ApiKeyLocation.Query },
							 IsCookie: scheme is { Type: SecuritySchemeType.ApiKey, In: ApiKeyLocation.Cookie },
							 AuthorizationScheme: scheme.ToAuthorizationScheme()
						 )]
		);

		return new SourceEntry(
			Key: $"{baseNamespace}.{className}.cs",
			SourceText: handlebarsFactory.Handlebars.ProcessCredentials(template)
		);
	}

	public SourcesResult GetSources()
	{
		var diagnostic = new OpenApiTransformDiagnostic();
		var operations = TransformOperations(diagnostic);
		var credentials = TransformCredentials();
		return new(credentials == null ? [operations] : [operations, credentials], [.. diagnostic.Diagnostics]);
	}
}
