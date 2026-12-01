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
/// The Minimal API output validates requests with the Microsoft.Extensions.Validation APIs of .NET 11, so the
/// generator warns at each Minimal API document of a project without them.
/// </summary>
public class MinimalApiValidationShould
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
	// Only the Minimal API output validates requests this way
	[InlineData("DPDGenerateMvcServer", false, false)]
	public void Warn_that_validation_needs_NET_11(string output, bool net11, bool expected)
	{
		// The SDK defines NET11_0_OR_GREATER for .NET 11 and later
		var source = CSharpSyntaxTree.ParseText("", new CSharpParseOptions(preprocessorSymbols: net11 ? ["NET11_0_OR_GREATER"] : []));
		var schemaPath = Path.Combine(Path.GetTempPath(), "minimal-api.yaml");

		var result = CSharpGeneratorDriver.Create(
			[BuiltGenerator.Create().AsSourceGenerator()],
			additionalTexts: [new InMemoryAdditionalText(schemaPath, Schema)],
			optionsProvider: new OptionsProvider(new Dictionary<string, string>
			{
				["build_metadata.additionalfiles." + output] = "true",
				["build_metadata.additionalfiles.Namespace"] = "Consumer",
			})
		).RunGenerators(CSharpCompilation.Create("Consumer", [source], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)])).GetRunResult();

		var diagnostics = result.Diagnostics.Where(d => d.Id == "DPDAPI007").ToArray();
		Assert.Equal(expected, diagnostics.Length == 1);
		Assert.All(diagnostics, d => Assert.EndsWith("minimal-api.yaml", d.Location.GetLineSpan().Path));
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
