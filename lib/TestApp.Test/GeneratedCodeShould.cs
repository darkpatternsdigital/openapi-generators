using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DarkPatterns.OpenApiCodegen.Json.Extensions;
using Microsoft.AspNetCore.Mvc;
using VerifyXunit;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.Mvc.TestApp;

/// <summary>
/// Snapshots everything the source generator emits for TestApp (EmitCompilerGeneratedFiles),
/// so changes to generated code show up as diffs in review.
/// </summary>
public partial class GeneratedCodeShould
{
	private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(ThisDirectory(), "..", ".."));

	[Fact]
	public Task MatchSnapshots()
	{
		var generatorOutput = Directory.GetDirectories(
			Path.Combine(RepoRoot, "lib", "TestApp", "generated"),
			"DarkPatterns.OpenApiCodegen.CSharp.OpenApiCSharpGenerator",
			SearchOption.AllDirectories
		).Single();

		return Verifier.VerifyDirectory(generatorOutput)
			.UseDirectory("Snapshots")
			.AddScrubber(ScrubGeneratorVersion);
	}

	// The generator version changes with every release
	private static void ScrubGeneratorVersion(StringBuilder text)
	{
		var result = GeneratorVersion().Replace(text.ToString(), " v{Version})");
		text.Clear().Append(result);
	}

	// An omitted value is null, so overrides see the difference from a value sent as null
	[Fact]
	public void Declare_optional_values_as_nullable()
	{
		var nullability = new NullabilityInfoContext();
		var optionalParameters = (
			from type in typeof(Program).Assembly.GetTypes()
			where type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type) && type.Name.EndsWith("ControllerBase", StringComparison.Ordinal)
			from method in type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
			where method.IsAbstract
			from parameter in method.GetParameters()
			where parameter.ParameterType.IsGenericType && parameter.ParameterType.GetGenericTypeDefinition() == typeof(IOptional<>)
			select parameter
		).ToArray();

		Assert.NotEmpty(optionalParameters);
		Assert.All(optionalParameters, parameter =>
			Assert.True(nullability.Create(parameter).ReadState == NullabilityState.Nullable, $"{parameter.Member.DeclaringType}.{parameter.Member.Name}({parameter.Name})"));
	}

	[GeneratedRegex(@" v\d+(\.\d+){3}\)")]
	private static partial Regex GeneratorVersion();

	private static string ThisDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
