using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using DarkPatterns.OpenApi.CSharp;
using DarkPatterns.OpenApi.Transformations;
using static DarkPatterns.OpenApiCodegen.Client.CSharp.OptionsHelpers;
using static DarkPatterns.OpenApiCodegen.TestUtils.DocumentHelpers;
using DarkPatterns.OpenApiCodegen.TestUtils;
using DarkPatterns.OpenApiCodegen.Handlebars;
using DarkPatterns.OpenApiCodegen.CSharp.Client;
using DarkPatterns.OpenApiCodegen.CSharp.WebhookClient;

namespace DarkPatterns.OpenApiCodegen.Client.CSharp;

internal class DynamicCompilation
{
	public static readonly string[] SystemTextCompilationRefPaths = {
			Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "netstandard.dll"),
			Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.Runtime.dll"),
			typeof(System.AttributeUsageAttribute).Assembly.Location,
			typeof(System.Linq.Enumerable).Assembly.Location,
			typeof(System.ComponentModel.TypeConverter).Assembly.Location,
			typeof(System.ComponentModel.TypeConverterAttribute).Assembly.Location,
			typeof(System.ComponentModel.DataAnnotations.RequiredAttribute).Assembly.Location,
			typeof(System.Text.Json.JsonSerializer).Assembly.Location,
			typeof(System.Net.Http.Json.JsonContent).Assembly.Location,
			// System.Text.Json's PipeReader overloads, which overload resolution needs since .NET 10
			Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.IO.Pipelines.dll"),

			Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.Net.Http.dll"),
			Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.Net.Primitives.dll"),
			typeof(Uri).Assembly.Location,
			typeof(System.Web.HttpUtility).Assembly.Location,
			typeof(System.Collections.Specialized.NameValueCollection).Assembly.Location,
			typeof(DarkPatterns.OpenApiCodegen.Json.Extensions.JsonStringEnumPropertyNameConverter).Assembly.Location,
	};

	/// <summary>The generated C# source files, by name; asserts that generation reports no diagnostics.</summary>
	public static IReadOnlyDictionary<string, string> GetGeneratedSources(string documentName, Action<CSharpSchemaOptions>? configureOptions = null, bool webhooks = false)
	{
		var registry = DocumentLoader.CreateRegistry();
		var docResult = GetOpenApiDocument(documentName, registry);
		Assert.NotNull(docResult.Result);
		var options = LoadOptions();
		configureOptions?.Invoke(options);

		var transformer = TransformSettings.BuildComposite(registry, "", [
			webhooks
				? (s) => new WebhookClientTransformerFactory(s).Build(docResult, options)
				: (s) => new ClientTransformerFactory(s).Build(docResult, options),
			(s) => new CSharpSchemaSourceProvider(s, options)
		]);

		var generated = transformer.GetSources();

		Assert.Empty(generated.Diagnostics);

		return generated.Sources.ToDictionary(e => e.Key, e => e.SourceText);
	}

	public static byte[] GetGeneratedLibrary(string documentName, Action<CSharpSchemaOptions>? configureOptions = null, bool webhooks = false)
	{
		var sources = GetGeneratedSources(documentName, configureOptions, webhooks);

		// The tests run on .NET 5+, so compile the generated code that needs it, such as credentials
		var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp11).WithPreprocessorSymbols("NET5_0_OR_GREATER");
		var syntaxTrees = sources.Select(e => CSharpSyntaxTree.ParseText(e.Value, options: parseOptions, path: e.Key)).ToArray();

		string assemblyName = Path.GetRandomFileName();
		MetadataReference[] references = SystemTextCompilationRefPaths.Select(r => MetadataReference.CreateFromFile(r)).ToArray();

		CSharpCompilation compilation = CSharpCompilation.Create(assemblyName)
			.WithReferences(references)
			.AddSyntaxTrees(syntaxTrees)
			.WithOptions(new CSharpCompilationOptions(
				OutputKind.DynamicallyLinkedLibrary,
				assemblyIdentityComparer: DesktopAssemblyIdentityComparer.Default
			)
		);

		using var ms = new MemoryStream();
		var result = compilation.Emit(ms);

		Assert.All(result.Diagnostics, diagnostic =>
		{
			Assert.False(diagnostic.IsWarningAsError || diagnostic.Severity == DiagnosticSeverity.Error);
		});
		Assert.True(result.Success);
		return ms.ToArray();
	}
}
