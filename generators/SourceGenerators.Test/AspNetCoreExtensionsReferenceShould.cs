using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace DarkPatterns.OpenApiCodegen;

/// <summary>
/// The Minimal API output uses DarkPatterns.OpenApiCodegen.AspNetCore.Extensions, which consumers reference
/// themselves, so the generator checks that reference for each Minimal API document.
/// </summary>
public class AspNetCoreExtensionsReferenceShould
{
	private const string Schema = """
		openapi: 3.0.3
		info: { title: Reference, version: 1.0.0 }
		paths:
		  /value:
		    get:
		      operationId: getValue
		      responses:
		        '204': { description: OK }
		""";

	[Theory]
	[InlineData("DPDGenerateMinimalApi", false, true)]
	[InlineData("DPDGenerateMinimalApi", true, false)]
	// An MVC document uses it only for security requirements [Authorize] can't express; MvcSecurityShould covers those
	[InlineData("DPDGenerateMvcServer", false, false)]
	public void Report_a_missing_reference_at_Minimal_API_documents(string output, bool referenced, bool expected)
	{
		MetadataReference[] references = [
			MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
			.. referenced ? [CreateReference("DarkPatterns.OpenApiCodegen.AspNetCore.Extensions")] : Array.Empty<MetadataReference>(),
		];
		var schemaPath = Path.Combine(Path.GetTempPath(), "minimal-api.yaml");

		var result = CSharpGeneratorDriver.Create(
			[BuiltGenerator.Create().AsSourceGenerator()],
			additionalTexts: [new InMemoryAdditionalText(schemaPath, Schema)],
			optionsProvider: new OptionsProvider(new Dictionary<string, string>
			{
				["build_metadata.additionalfiles." + output] = "true",
				["build_metadata.additionalfiles.Namespace"] = "Consumer",
			})
		).RunGenerators(CSharpCompilation.Create("Consumer", references: references)).GetRunResult();

		var diagnostics = result.Diagnostics.Where(d => d.Id == "DPDAPI006").ToArray();
		Assert.Equal(expected, diagnostics.Length == 1);
		Assert.All(diagnostics, d => Assert.EndsWith("minimal-api.yaml", d.Location.GetLineSpan().Path));
	}

	private const string SchemaWithModel = """
		openapi: 3.0.3
		info: { title: Reference, version: 1.0.0 }
		paths:
		  /value:
		    get:
		      operationId: getValue
		      responses:
		        '200':
		          description: OK
		          content:
		            application/json:
		              schema: { $ref: '#/components/schemas/Value' }
		components:
		  schemas:
		    Value:
		      type: object
		      properties:
		        name: { type: string }
		""";

	[Theory]
	[InlineData(true, true)]
	// The validation partials implement the package's interfaces, so they'd break the build
	[InlineData(false, false)]
	public void Generate_model_validation_only_with_the_reference(bool referenced, bool expected)
	{
		MetadataReference[] references = [
			MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
			.. referenced ? [CreateReference("DarkPatterns.OpenApiCodegen.AspNetCore.Extensions")] : Array.Empty<MetadataReference>(),
		];
		var schemaPath = Path.Combine(Path.GetTempPath(), "minimal-api-model.yaml");

		var result = CSharpGeneratorDriver.Create(
			[BuiltGenerator.Create().AsSourceGenerator()],
			additionalTexts: [new InMemoryAdditionalText(schemaPath, SchemaWithModel)],
			optionsProvider: new OptionsProvider(new Dictionary<string, string>
			{
				["build_metadata.additionalfiles.DPDGenerateMinimalApi"] = "true",
				["build_metadata.additionalfiles.Namespace"] = "Consumer",
			})
		).RunGenerators(CSharpCompilation.Create("Consumer", references: references)).GetRunResult();

		var sources = result.Results.SelectMany(r => r.GeneratedSources).Select(s => s.SourceText.ToString()).ToArray();
		Assert.Contains(sources, s => s.Contains("record Value", StringComparison.Ordinal));
		Assert.Equal(expected, sources.Any(s => s.Contains("IOpenApiValidatable", StringComparison.Ordinal)));
	}

	private static MetadataReference CreateReference(string assemblyName)
	{
		var library = CSharpCompilation.Create(assemblyName, [], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
		using var stream = new MemoryStream();
		Assert.True(library.Emit(stream).Success);
		return MetadataReference.CreateFromImage(stream.ToArray());
	}

	private sealed class InMemoryAdditionalText(string path, string text) : AdditionalText
	{
		public override string Path => path;
		public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
	}

	private sealed class OptionsProvider(IReadOnlyDictionary<string, string> fileOptions) : AnalyzerConfigOptionsProvider
	{
		public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(new Dictionary<string, string>());
		public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
		public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options(fileOptions);

		private sealed class Options(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
		{
			public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) =>
				values.TryGetValue(key, out value);
		}
	}
}
