using Json.Pointer;
using DarkPatterns.OpenApi.Transformations;
using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.Json.Specifications;
using DarkPatterns.Json.Specifications.Keywords.Draft2020_12Applicator;
using DarkPatterns.Json.Specifications.Keywords.Draft2020_12Validation;
using System;
using System.Collections.Generic;
using System.Linq;
using DarkPatterns.OpenApiCodegen.CSharp.Client.Templates;
using DarkPatterns.OpenApi.CSharp;
using DarkPatterns.Json.Documents;

namespace DarkPatterns.OpenApiCodegen.CSharp.Client;

class OperationVisitor(ISchemaRegistry schemaRegistry, CSharpSchemaOptions options, string controllerClassName, Func<Uri, string> toSourceReference, IReadOnlyList<OpenApiSecurityRequirement>? documentSecurityRequirements = null) : OpenApiDocumentVisitor<OperationVisitor.Argument>
{
	private readonly CSharpInlineSchemas inlineSchemas = new(options, schemaRegistry.DocumentRegistry);

	public record Argument(
		OpenApiTransformDiagnostic Diagnostic,
		RegisterControllerOperation RegisterControllerOperation,
		OperationBuilder? Builder = null,
		OpenApiPath? CurrentPath = null,
		OpenApiOperation? CurrentOperation = null
	);
	public delegate void RegisterControllerOperation(Operation operation);

	public class OperationBuilder
	{
		public OperationBuilder(OpenApiOperation operation)
		{
			Operation = operation;
		}

		public List<Func<OperationParameter[], OperationRequestBody>> RequestBodies { get; } = new();

		public OperationResponse? DefaultResponse { get; set; }
		public Dictionary<int, OperationResponse> StatusResponses { get; } = new();
		public Dictionary<int, OperationResponse> RangeResponses { get; } = new();
		public List<OperationSecurityRequirement> SecurityRequirements { get; } = new();
		public List<OperationParameter> SharedParameters { get; } = new();
		public OpenApiOperation Operation { get; }
	}

	public override void VisitWebhook(OpenApiPath value, string key, Argument? argument)
	{
	}

	public override void Visit(OpenApiPath path, Argument argument)
	{
		base.Visit(path, argument with { CurrentPath = path });
	}

	public override void Visit(OpenApiOperation operation, string httpMethod, Argument argument)
	{
		if (argument.CurrentPath is not OpenApiPath pathObj)
			throw new ArgumentException("Could not find path in argument; be sure to visit a whole OpenAPI doc", nameof(argument));
		var path = JsonPointer.Parse(pathObj.Id.Fragment).Segments.Last().Value;
		if (path == null)
			throw new ArgumentException("Context is not initialized properly - key expected for path items", nameof(argument));

		var builder = new OperationBuilder(operation);

		var operationId = operation.OperationId ?? httpMethod + path;
		var noBody = OperationRequestBodyFactory(operationId, null, Enumerable.Empty<OperationParameter>(), false);
		if (operation.RequestBody == null || !operation.RequestBody.Required)
			builder.RequestBodies.Add(noBody);

		base.Visit(operation, httpMethod, argument with { Builder = builder, CurrentOperation = operation });

		var sharedParameters = builder.SharedParameters.ToArray();
		var requestBodies = builder.RequestBodies.DefaultIfEmpty(noBody).Select(transform => transform(sharedParameters))
			.Where(body => body.RequestBodyType != "application/xml") // exclude xml, since we don't support it
			.ToArray();
		if (requestBodies.Length > 0)
		{
			argument.RegisterControllerOperation(
				new Operation(
				 HttpMethod: CSharpNaming.ToTitleCaseIdentifier(httpMethod, []),
				 Summary: operation.Summary,
				 Description: operation.Description,
				 Name: CSharpNaming.ToTitleCaseIdentifier(operationId, options.ReservedIdentifiers("ControllerBase", options.ClientSecurity ? [controllerClassName, "SecurityRequirements"] : [controllerClassName])),
				 Path: path,
				 RequestBodies: requestBodies,
				 HasQueryStringEmbedded: path.Contains("?"),
				 Responses: new OperationResponses(
					 DefaultResponse: builder.DefaultResponse,
					 StatusResponse: new(builder.StatusResponses),
					 RangeResponse: new(builder.RangeResponses)
				 ),
				 SecurityRequirements: operation.SecurityRequirements == null
					? [.. (documentSecurityRequirements ?? []).Select(ToSecurityRequirement)]
					: builder.SecurityRequirements.ToArray(),
				 SourceReference: toSourceReference(operation.Id)
			 ));
		}
	}

	public override void Visit(OpenApiParameter param, Argument argument)
	{
		var info = param.Schema?.ResolveSchemaInfo();
		var dataType = inlineSchemas.SafeToInlineDataType(param.Schema, argument.Diagnostic) ?? CSharpInlineSchemas.AnyObject;
		argument.Builder?.SharedParameters.Add(new OperationParameter(
			RawName: param.Name,
			ParamName: CSharpNaming.ToParameterName(param.Name, options.ReservedIdentifiers()),
			Description: param.Description,
			DataType: dataType.Text,
			DataTypeNullable: dataType.Nullable,
			DataTypeEnumerable: dataType.IsEnumerable,
			IsPathParam: param.In == ParameterLocation.Path,
			IsQueryParam: param.In == ParameterLocation.Query,
			IsHeaderParam: param.In == ParameterLocation.Header,
			IsCookieParam: param.In == ParameterLocation.Cookie,
			IsBodyParam: false,
			IsFormParam: false,
			Required: param.Required,
			Pattern: info?.TryGetAnnotation<PatternKeyword>()?.Pattern,
			MinLength: info?.TryGetAnnotation<MinLengthKeyword>()?.Value,
			MaxLength: info?.TryGetAnnotation<MaxLengthKeyword>()?.Value,
			Minimum: info?.TryGetAnnotation<MinimumKeyword>()?.Value,
			Maximum: info?.TryGetAnnotation<MaximumKeyword>()?.Value
		));
	}
	public override void Visit(OpenApiResponse response, int? statusCode, Argument argument) =>
		VisitResponse(response, statusCode, null, argument);
	public override void VisitStatusCodeRange(OpenApiResponse response, int statusCodeClass, Argument argument) =>
		VisitResponse(response, null, statusCodeClass, argument);
	private void VisitResponse(OpenApiResponse response, int? statusCode, int? statusCodeClass, Argument argument)
	{
		string statusCodeName;
		if (statusCodeClass.HasValue)
			statusCodeName = HttpStatusCodes.StatusCodeRangeNames[statusCodeClass.Value];
		else if (!statusCode.HasValue)
			statusCodeName = "other status code";
		else if (!HttpStatusCodes.StatusCodeNames.TryGetValue(statusCode.Value, out statusCodeName))
			statusCodeName = $"status code {statusCode}";
		if (argument.Builder?.Operation is not OpenApiOperation op)
			throw new ArgumentException("Could not find operation in argument; be sure to visit a whole OpenAPI doc", nameof(argument));
		var content = response.Content;
		var contentCount = content?.Count ?? 0;

		var result = new OperationResponse(
			Description: response.Description,
			Content: (from entry in (from c in content ?? Enumerable.Empty<KeyValuePair<string, OpenApiMediaTypeObject>>()
									 select (c.Key, c.Value.Schema)).DefaultIfEmpty((Key: "", Schema: null))
					  let dataType = entry.Schema != null ? inlineSchemas.SafeToInlineDataType(entry.Schema, argument.Diagnostic) : null
					  let kind = MediaTypes.Classify(entry.Key)
					  select new OperationResponseContentOption(
						  MediaType: entry.Key,
						  ResponseMethodName: CSharpNaming.ToTitleCaseIdentifier($"{(contentCount > 1 ? entry.Key : "")} {statusCodeName}", options.ReservedIdentifiers()),
						  DataType: CSharpMediaTypes.ToBodyType(kind, dataType?.Text),
						  IsJson: kind == MediaTypeKind.Json,
						  IsText: kind == MediaTypeKind.Text,
						  IsRaw: kind == MediaTypeKind.Raw,
						  MediaTypeCondition: CSharpMediaTypes.ToCondition(entry.Key, "mediaType")
					  )).ToArray(),
			Headers: (from entry in response.Headers
					  let required = entry.Required
					  let info = entry.Schema?.ResolveSchemaInfo()
					  let dataType = inlineSchemas.SafeToInlineDataType(entry.Schema, argument.Diagnostic)
					  select new OperationResponseHeader(
						  RawName: entry.Name,
						  ParamName: CSharpNaming.ToParameterName("header " + entry.Name, options.ReservedIdentifiers()),
						  PropertyName: CSharpNaming.ToPropertyName(entry.Name, options.ReservedIdentifiers("object", "ResponseHeaders")),
						  Description: entry.Description,
						  DataType: dataType.Text,
						  DataTypeNullable: dataType.Nullable,
						  Required: entry.Required,
						  Pattern: info?.TryGetAnnotation<PatternKeyword>()?.Pattern,
						  MinLength: info?.TryGetAnnotation<MinLengthKeyword>()?.Value,
						  MaxLength: info?.TryGetAnnotation<MaxLengthKeyword>()?.Value,
						  Minimum: info?.TryGetAnnotation<MinimumKeyword>()?.Value,
						  Maximum: info?.TryGetAnnotation<MaximumKeyword>()?.Value
					  )).ToArray()
		);

		if (statusCodeClass.HasValue)
			argument.Builder.RangeResponses.Add(statusCodeClass.Value, result);
		else if (statusCode.HasValue)
			argument.Builder.StatusResponses.Add(statusCode.Value, result);
		else
			argument.Builder.DefaultResponse = result;
	}
	//public override void Visit(OpenApiRequestBody requestBody, Argument argument)
	//{
	//}
	public override void Visit(OpenApiMediaTypeObject mediaType, Argument argument)
	{
		// All media type visitations should be for request bodies
		var mimeType = mediaType.GetLastContextPart();

		var isForm = mimeType == "application/x-www-form-urlencoded";

		var singleContentType = argument.Builder?.Operation.RequestBody?.Content?.Count is not > 1;

		var mediaTypeSchemaInfo = mediaType.Schema?.ResolveSchemaInfo();
		var parameters = (isForm ? GetFormParams() : GetStandardParams()).ToArray();
		// A text/* body with a string schema is sent as the string itself, not as JSON
		var isText = !isForm && MediaTypes.Classify(mimeType) == MediaTypeKind.Text && parameters.All(p => p.DataType is "string" or "string?");
		argument.Builder?.RequestBodies.Add(OperationRequestBodyFactory(argument.Builder?.Operation.OperationId + (singleContentType ? "" : mimeType), mimeType, parameters, isForm, isText));

		IEnumerable<OperationParameter> GetFormParams() =>
			from param in mediaTypeSchemaInfo?.TryGetAnnotation<PropertiesKeyword>()?.Properties
			let required = mediaTypeSchemaInfo?.TryGetAnnotation<RequiredKeyword>()?.RequiredProperties.Contains(param.Key) ?? false
			let info = param.Value?.ResolveSchemaInfo()
			let dataType = inlineSchemas.SafeToInlineDataType(param.Value, argument.Diagnostic)
			select new OperationParameter(
				RawName: param.Key,
				ParamName: CSharpNaming.ToParameterName(param.Key, options.ReservedIdentifiers()),
				Description: null,
				DataType: dataType.Text,
				DataTypeNullable: dataType.Nullable,
				DataTypeEnumerable: dataType.IsEnumerable,
				IsPathParam: false,
				IsQueryParam: false,
				IsHeaderParam: false,
				IsCookieParam: false,
				IsBodyParam: false,
				IsFormParam: true,
				Required: required,
				Pattern: info?.TryGetAnnotation<PatternKeyword>()?.Pattern,
				MinLength: info?.TryGetAnnotation<MinLengthKeyword>()?.Value,
				MaxLength: info?.TryGetAnnotation<MaxLengthKeyword>()?.Value,
				Minimum: info?.TryGetAnnotation<MinimumKeyword>()?.Value,
				Maximum: info?.TryGetAnnotation<MaximumKeyword>()?.Value
			);
		IEnumerable<OperationParameter> GetStandardParams() =>
			from ct in new[] { mediaType }
			let info = ct.Schema?.ResolveSchemaInfo()
			let dataType = inlineSchemas.SafeToInlineDataType(ct.Schema, argument.Diagnostic)
			select new OperationParameter(
				RawName: null,
				ParamName: CSharpNaming.ToParameterName(argument.Builder?.Operation.OperationId + " body", options.ReservedIdentifiers()),
				Description: null,
				DataType: dataType.Text,
				DataTypeNullable: dataType.Nullable,
				DataTypeEnumerable: dataType.IsEnumerable,
				IsPathParam: false,
				IsQueryParam: false,
				IsHeaderParam: false,
				IsCookieParam: false,
				IsBodyParam: true,
				IsFormParam: false,
				Required: argument.Builder?.Operation.RequestBody?.Required ?? false,
				Pattern: info?.TryGetAnnotation<PatternKeyword>()?.Pattern,
				MinLength: info?.TryGetAnnotation<MinLengthKeyword>()?.Value,
				MaxLength: info?.TryGetAnnotation<MaxLengthKeyword>()?.Value,
				Minimum: info?.TryGetAnnotation<MinimumKeyword>()?.Value,
				Maximum: info?.TryGetAnnotation<MaximumKeyword>()?.Value
		   );
	}

	private Func<OperationParameter[], OperationRequestBody> OperationRequestBodyFactory(string operationName, string? requestBodyMimeType, IEnumerable<OperationParameter> parameters, bool isForm, bool isText = false)
	{
		return sharedParams => new OperationRequestBody(
			 Name: CSharpNaming.ToTitleCaseIdentifier(operationName, options.ReservedIdentifiers()),
			 IsForm: isForm,
			 IsText: isText,
			 IsFile: parameters.Any(t => t.IsFile),
			 HasQueryParam: sharedParams.Concat(parameters).Any(p => p.IsQueryParam),
			 HasCookieParam: sharedParams.Concat(parameters).Any(p => p.IsCookieParam),
			 RequestBodyType: requestBodyMimeType,
			 AllParams: sharedParams.Concat(parameters)
		 );
	}

	public override void Visit(OpenApiSecurityRequirement securityRequirement, Argument argument)
	{
		argument.Builder?.SecurityRequirements.Add(ToSecurityRequirement(securityRequirement));
	}

	private static OperationSecurityRequirement ToSecurityRequirement(OpenApiSecurityRequirement securityRequirement)
	{
		return new OperationSecurityRequirement(
			(from scheme in securityRequirement.SchemeRequirements
			 select new OperationSecuritySchemeRequirement(scheme.SchemeName, scheme.ScopeNames.ToArray())).ToArray());
	}
}
