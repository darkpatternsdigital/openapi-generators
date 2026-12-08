using DarkPatterns.OpenApi.CSharp;
using DarkPatterns.OpenApiCodegen.CSharp.MinimalApi.Templates;
using DarkPatterns.OpenApiCodegen.Handlebars;
using HandlebarsDotNet;
using System.IO;

namespace DarkPatterns.OpenApiCodegen.CSharp.MinimalApi;

public static class MinimalApiHandlebarsTemplateProcess
{
	public static IHandlebars CreateHandlebars()
	{
		var result = CSharpHandlebarsCommon.CreateHandlebars();

		result.AddTemplatesAdjacentToType(typeof(MinimalApiHandlerTemplate));

		return result;
	}

	public static string ProcessMinimalApiHandler(this IHandlebars handlebars, MinimalApiHandlerTemplate handlerTemplate) =>
		Process(handlebars, "minimalApiHandler", handlerTemplate);

	public static string ProcessMinimalApiEndpoints(this IHandlebars handlebars, MinimalApiEndpointsTemplate endpointsTemplate) =>
		Process(handlebars, "minimalApiEndpoints", endpointsTemplate);

	private static string Process<T>(IHandlebars handlebars, string templateName, T model)
	{
		var template = handlebars.Configuration.RegisteredTemplates[templateName];

		using var sr = new StringWriter();
		var dict = HandlebarsTemplateProcess.ToDictionary(model);
		template(sr, dict);
		return sr.ToString();
	}
}
