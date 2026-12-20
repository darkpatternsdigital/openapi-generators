using System.Linq;
using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.OpenApi.Transformations;
using DarkPatterns.OpenApi.TypeScript;
using DarkPatterns.OpenApiCodegen.Client.TypeScript.Templates;
using DarkPatterns.OpenApiCodegen.Handlebars;

namespace DarkPatterns.OpenApiCodegen.Client.TypeScript;

public class CredentialsTransformer(TransformSettings settings, OpenApiDocument document, TypeScriptSchemaOptions options, HandlebarsFactory handlebarsFactory) : ISourceProvider
{
	internal static bool IncludesSecurity(OpenApiDocument document, TypeScriptSchemaOptions options) =>
		options.ClientSecurity && document.SecuritySchemes.Count > 0;

	public SourcesResult GetSources()
	{
		if (!IncludesSecurity(document, options))
			return new([], []);

		var template = new CredentialsTemplate(
			Header: settings.Header(document.Id),
			Schemes: [.. from entry in document.SecuritySchemes
						 let scheme = entry.Value
						 select new CredentialScheme(
							 SchemeName: entry.Key,
							 Description: scheme.Description,
							 In: scheme.Type == SecuritySchemeType.ApiKey
								? scheme.In switch
								{
									ApiKeyLocation.Query => "query",
									ApiKeyLocation.Cookie => "cookie",
									_ => "header",
								}
								: "authorization",
							 ParameterName: scheme.Type == SecuritySchemeType.ApiKey ? scheme.Name : null,
							 AuthorizationScheme: scheme.ToAuthorizationScheme()
						 )]
		);

		return new([new SourceEntry(
			Key: "credentials.ts",
			SourceText: handlebarsFactory.Handlebars.ProcessCredentials(template)
		)], []);
	}
}
