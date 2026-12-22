using DarkPatterns.OpenApi.Transformations;
using DarkPatterns.OpenApi.Abstractions;
using DarkPatterns.Json.Specifications;
using DarkPatterns.Json.Specifications.Keywords.Draft2020_12Applicator;
using DarkPatterns.Json.Specifications.Keywords.Draft2020_12Validation;
using DarkPatterns.OpenApi.TypeScript;
using DarkPatterns.OpenApiCodegen.Client.TypeScript.Templates;
using System;
using System.Collections.Generic;
using System.Linq;
using DarkPatterns.Json.Documents;

namespace DarkPatterns.OpenApiCodegen.Client.TypeScript
{

	class OperationBuilderVisitor : OpenApiDocumentVisitor<OperationBuilderVisitor.Argument>
	{
		private const string formMimeType = "application/x-www-form-urlencoded";
		private readonly TypeScriptInlineSchemas inlineSchemas;
		private readonly TypeScriptSchemaOptions options;
		private readonly Func<Uri, string> toSourceReference;

		public record Argument(
			OpenApiTransformDiagnostic Diagnostic,
			OperationBuilder Builder,
			OpenApiPath? CurrentPath = null
		);

		public class OperationBuilder
		{
			public OperationBuilder(OpenApiOperation operation)
			{
				Operation = operation;
			}

			public List<OperationRequestBody> RequestBodies { get; } = new();

			public OperationResponse? DefaultResponse { get; set; }
			public Dictionary<int, OperationResponse> StatusResponses { get; } = new();
			public Dictionary<int, OperationResponse> RangeResponses { get; } = new();
			public List<OperationSecurityRequirement> SecurityRequirements { get; } = new();
			public List<OperationParameter> SharedParameters { get; } = new();
			public OpenApiOperation Operation { get; }
		}

		public OperationBuilderVisitor(DocumentRegistry registry, TypeScriptSchemaOptions options, Func<Uri, string> toSourceReference)
		{
			this.inlineSchemas = new TypeScriptInlineSchemas(options, registry);
			this.options = options;
			this.toSourceReference = toSourceReference;
		}

		public override void Visit(OpenApiPath path, Argument argument)
		{
			base.Visit(path, argument with { CurrentPath = path });
		}

		public override void Visit(OpenApiOperation operation, string httpMethod, Argument argument)
		{
			if (argument.CurrentPath is not OpenApiPath)
				throw new ArgumentException("Could not find path in argument; be sure to visit a whole OpenAPI doc", nameof(argument));

			base.Visit(operation, httpMethod, argument);
		}

		public override void Visit(OpenApiParameter param, Argument argument)
		{
			var info = param.Schema?.ResolveSchemaInfo();
			var dataType = inlineSchemas.ToInlineDataType(param.Schema);
			argument.Builder?.SharedParameters.Add(new Templates.OperationParameter(
				RawName: param.Name,
				RawNameWithCurly: $"{{{param.Name}}}",
				ParamName: TypeScriptNaming.ToParameterName(param.Name, options.ReservedIdentifiers()),
				Description: param.Description,
				DataType: dataType.Text,
				DataTypeEnumerable: dataType.IsEnumerable,
				DataTypeNullable: dataType.Nullable,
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

		internal Operation ToOperationTemplate(OpenApiOperation operation, string httpMethod, string path, OperationBuilder builder)
		{
			var sharedParameters = builder.SharedParameters.ToArray();
			var operationId = operation.OperationId ?? $"{httpMethod} {path}";
			return (
				new Templates.Operation(
					HttpMethod: httpMethod,
					Summary: operation.Summary,
					Description: operation.Description,
					Name: TypeScriptNaming.ToMethodName(operationId, options.ReservedIdentifiers()),
					Path: path,
					AllowNoBody: operation.RequestBody is not { Required: true, Content.Count: > 0, },
					HasFormRequest: operation.RequestBody?.Content?.Any(kvp => kvp.Key == formMimeType) ?? false,
					Imports: inlineSchemas.GetImportStatements(GetSchemas(), Enumerable.Empty<JsonSchema>(), "./operation/").ToArray(),
					SharedParams: sharedParameters,
					RequestBodies: builder.RequestBodies.ToArray(),
					Responses: new Templates.OperationResponses(
						DefaultResponse: builder.DefaultResponse,
						StatusResponse: new(builder.StatusResponses),
						RangeResponse: new(builder.RangeResponses)
					),
					SecurityRequirements: builder.SecurityRequirements.ToArray(),
					HasQueryParams: operation.Parameters.Any(p => p.In == ParameterLocation.Query),
					SourceReference: toSourceReference(operation.Id)
				));

			IEnumerable<JsonSchema> GetSchemas()
			{
				return from set in new[]
						{
						from resp in GetResponses()
						from body in resp.Content?.Values ?? Enumerable.Empty<OpenApiMediaTypeObject>()
						select body.Schema,
						from resp in GetResponses()
						from header in resp.Headers
						select header.Schema,
						from p in operation.Parameters
						select p.Schema,
						from mediaType in operation.RequestBody?.Content?.Values ?? Enumerable.Empty<OpenApiMediaTypeObject>()
						select mediaType.Schema,
						// Form bodies are typed field by field, so each field's type needs importing
						from mediaType in operation.RequestBody?.Content ?? Enumerable.Empty<KeyValuePair<string, OpenApiMediaTypeObject>>()
						where mediaType.Key == formMimeType
						from property in mediaType.Value.Schema?.ResolveSchemaInfo()?.TryGetAnnotation<PropertiesKeyword>()?.Properties.Values ?? Enumerable.Empty<JsonSchema>()
						select property
					}
					   from schema in set
					   select schema;

			}
			IEnumerable<OpenApiResponse> GetResponses()
			{
				if (operation.Responses == null) return Enumerable.Empty<OpenApiResponse>();
				var result = operation.Responses.StatusCodeResponses.Values.Concat(operation.Responses.StatusCodeRangeResponses.Values);
				if (operation.Responses.Default != null)
					result = result.Append(operation.Responses.Default);
				return result;
			}
		}

		public override void Visit(OpenApiResponse response, int? statusCode, Argument argument) =>
			VisitResponse(response, statusCode, null, argument);
		public override void VisitStatusCodeRange(OpenApiResponse response, int statusCodeClass, Argument argument) =>
			VisitResponse(response, null, statusCodeClass, argument);
		private void VisitResponse(OpenApiResponse response, int? statusCode, int? statusCodeClass, Argument argument)
		{
			string? statusCodeName;
			if (statusCodeClass.HasValue)
				statusCodeName = HttpStatusCodes.StatusCodeRangeNames[statusCodeClass.Value];
			else if (!statusCode.HasValue)
				statusCodeName = "other status code";
			else if (!HttpStatusCodes.StatusCodeNames.TryGetValue(statusCode.Value, out statusCodeName))
				statusCodeName = $"status code {statusCode}";
			var content = response.Content;
			var contentCount = content?.Count ?? 0;

			var result = new OperationResponse(
				Description: response.Description,
				Content: (from entry in (from c in content ?? Enumerable.Empty<KeyValuePair<string, OpenApiMediaTypeObject>>()
										 select (c.Key, c.Value.Schema)).DefaultIfEmpty((Key: "", Schema: null))
						  // Every response media type is handled (JSON, text, or the raw body), so responses
						  // aren't filtered by allowedMimeTypes; that option now only limits request bodies.
						  let dataType = inlineSchemas.ToInlineDataType(entry.Schema)
						  let kind = MediaTypes.Classify(entry.Key)
						  select new OperationResponseContentOption(
							  MediaType: entry.Key,
							  ResponseMethodName: TypeScriptNaming.ToTitleCaseIdentifier($"{(contentCount > 1 ? entry.Key : "")} {statusCodeName}", options.ReservedIdentifiers()),
							  // No content: no data type, so the template writes `undefined`
							  DataType: kind switch
							  {
								  MediaTypeKind.Json => dataType.Text,
								  MediaTypeKind.Text => "string",
								  MediaTypeKind.Raw => "Blob",
								  _ => null,
							  }
						  )).ToArray(),
				Headers: (from entry in response.Headers
						  let required = entry.Required
						  let dataType = inlineSchemas.ToInlineDataType(entry.Schema) ?? TypeScriptInlineSchemas.AnyObject
						  let info = entry.Schema?.ResolveSchemaInfo()
						  let arrayItems = entry.Schema == null ? null : TypeScriptTypeInfo.From(entry.Schema) is { TypeAnnotation.AllowsArray: true, Items: JsonSchema items } ? items : null
						  select new Templates.OperationResponseHeader(
							  RawName: entry.Name,
							  ParamName: TypeScriptNaming.ToParameterName("header " + entry.Name, options.ReservedIdentifiers()),
							  Description: entry.Description,
							  DataType: dataType.Text,
							  ValueType: HeaderValueType(arrayItems ?? entry.Schema),
							  IsArray: arrayItems != null,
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
				argument.Builder?.RangeResponses.Add(statusCodeClass.Value, result);
			else if (statusCode.HasValue)
				argument.Builder?.StatusResponses.Add(statusCode.Value, result);
			else
				argument.Builder.DefaultResponse = result;
		}

		private static string HeaderValueType(JsonSchema? schema) =>
			schema == null ? "string" : TypeScriptTypeInfo.From(schema) switch
			{
				{ TypeAnnotation.AllowsNumber: true } or { TypeAnnotation.AllowsInteger: true } => "number",
				{ TypeAnnotation.AllowsBoolean: true } => "boolean",
				_ => "string",
			};

		public override void Visit(OpenApiMediaTypeObject mediaType, Argument argument)
		{
			// All media type visitations should be for request bodies
			var mimeType = mediaType.GetLastContextPart();
			if (!options.AllowedMimeTypes.Contains(mimeType))
				return;

			var isForm = mimeType == formMimeType;

			var singleContentType = argument.Builder?.Operation.RequestBody?.Content?.Count is not > 1;

			var mediaTypeSchemaInfo = mediaType.Schema?.ResolveSchemaInfo();
			argument.Builder?.RequestBodies.Add(OperationRequestBody(mimeType, isForm, isForm ? GetFormParams() : GetStandardParams()));

			IEnumerable<OperationParameter> GetFormParams() =>
				from param in mediaTypeSchemaInfo?.TryGetAnnotation<PropertiesKeyword>()?.Properties
				let required = mediaTypeSchemaInfo?.TryGetAnnotation<RequiredKeyword>()?.RequiredProperties.Contains(param.Key) ?? false
				let info = param.Value.ResolveSchemaInfo()
				let dataType = inlineSchemas.ToInlineDataType(param.Value)
				select new Templates.OperationParameter(
					RawName: param.Key,
					RawNameWithCurly: $"{{{param.Key}}}",
					ParamName: TypeScriptNaming.ToParameterName(param.Key, options.ReservedIdentifiers()),
					Description: null,
					DataType: dataType.Text,
					DataTypeEnumerable: dataType.IsEnumerable,
					DataTypeNullable: dataType.Nullable,
					IsPathParam: false,
					IsQueryParam: false,
					IsHeaderParam: false,
					IsCookieParam: false,
					IsBodyParam: false,
					IsFormParam: true,
					Required: required,
					Pattern: info.TryGetAnnotation<PatternKeyword>()?.Pattern,
					MinLength: info.TryGetAnnotation<MinLengthKeyword>()?.Value,
					MaxLength: info.TryGetAnnotation<MaxLengthKeyword>()?.Value,
					Minimum: info.TryGetAnnotation<MinimumKeyword>()?.Value,
					Maximum: info.TryGetAnnotation<MaximumKeyword>()?.Value
				);
			IEnumerable<OperationParameter> GetStandardParams() =>
				from ct in new[] { mediaType }
				let dataType = inlineSchemas.ToInlineDataType(ct.Schema)
				let ctInfo = ct.Schema?.ResolveSchemaInfo()
				select new Templates.OperationParameter(
				   RawName: null,
				   RawNameWithCurly: null,
				   ParamName: TypeScriptNaming.ToParameterName("body", options.ReservedIdentifiers()),
				   Description: null,
				   // As for responses: text bodies are strings and other non-JSON bodies are Blobs
				   DataType: MediaTypes.Classify(mimeType) switch
				   {
					   MediaTypeKind.Text => "string",
					   MediaTypeKind.Raw => "Blob",
					   _ => dataType.Text,
				   },
				   DataTypeEnumerable: dataType.IsEnumerable,
				   DataTypeNullable: dataType.Nullable,
				   IsPathParam: false,
				   IsQueryParam: false,
				   IsHeaderParam: false,
				   IsCookieParam: false,
				   IsBodyParam: true,
				   IsFormParam: false,
				   Required: true,
				   Pattern: ctInfo?.TryGetAnnotation<PatternKeyword>()?.Pattern,
				   MinLength: ctInfo?.TryGetAnnotation<MinLengthKeyword>()?.Value,
				   MaxLength: ctInfo?.TryGetAnnotation<MaxLengthKeyword>()?.Value,
				   Minimum: ctInfo?.TryGetAnnotation<MinimumKeyword>()?.Value,
				   Maximum: ctInfo?.TryGetAnnotation<MaximumKeyword>()?.Value
			   );
		}

		public static OperationRequestBody OperationRequestBody(string requestBodyMimeType, bool isForm, IEnumerable<OperationParameter> parameters)
		{
			return new Templates.OperationRequestBody(
				 RequestBodyType: requestBodyMimeType,
				 IsForm: isForm,
				 AllParams: parameters
			 );
		}

		public override void Visit(OpenApiSecurityRequirement securityRequirement, Argument argument)
		{
			argument.Builder?.SecurityRequirements.Add(ToSecurityRequirement(securityRequirement));
		}

		internal static OperationSecurityRequirement ToSecurityRequirement(OpenApiSecurityRequirement securityRequirement)
		{
			return new OperationSecurityRequirement(
				(from scheme in securityRequirement.SchemeRequirements
				 select new Templates.OperationSecuritySchemeRequirement(scheme.SchemeName, scheme.ScopeNames.ToArray())).ToArray());
		}
	}
}