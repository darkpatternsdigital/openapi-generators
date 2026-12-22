using DarkPatterns.OpenApi.TypeScript.Templates;
using DarkPatterns.OpenApiCodegen.Handlebars.Templates;
using System.Collections.Generic;
using System.Linq;

namespace DarkPatterns.OpenApiCodegen.Client.TypeScript.Templates;

public record OperationTemplate(
	PartialHeader Header,

	Operation Operation
);

public record Operation(
	string HttpMethod,
	string? Summary,
	string? Description,
	string Name,
	string Path,
	bool AllowNoBody,
	bool HasFormRequest,
	bool HasQueryParams,
	IEnumerable<OperationParameter> SharedParams,
	ImportStatement[] Imports,
	OperationRequestBody[] RequestBodies,
	OperationResponses Responses,
	OperationSecurityRequirement[] SecurityRequirements,
	string SourceReference
)
{
	public bool HasQueryInPath => Path.Contains('?');
	public bool HasCookieParams => SharedParams.Any(p => p.IsCookieParam);
	public bool IncludeSecurity { get; init; }
};

public record OperationParameter(
	string? RawName,
	string? RawNameWithCurly,
	string ParamName,
	string? Description,
	string DataType,
	bool DataTypeEnumerable,
	bool DataTypeNullable,
	bool IsPathParam,
	bool IsQueryParam,
	bool IsHeaderParam,
	bool IsCookieParam,
	bool IsBodyParam,
	bool IsFormParam,
	bool Required,
	string? Pattern,
	int? MinLength,
	int? MaxLength,
	decimal? Minimum,
	decimal? Maximum
)
{
	public bool IsUrlParam => IsPathParam || IsQueryParam;
}

public record OperationResponses(
	OperationResponse? DefaultResponse,
	Dictionary<int, OperationResponse> StatusResponse,
	// Keyed by the first digit of the status code range, such as 4 for `4XX`
	Dictionary<int, OperationResponse> RangeResponse
)
{
	public bool HasHeaders =>
		DefaultResponse?.Headers.Length > 0
		|| StatusResponse.Values.Any(response => response.Headers.Length > 0)
		|| RangeResponse.Values.Any(response => response.Headers.Length > 0);
}

public record OperationResponse(
	string Description,
	OperationResponseContentOption[] Content,
	OperationResponseHeader[] Headers
);

public record OperationResponseContentOption(
	string MediaType,
	string ResponseMethodName,
	string? DataType
);

public record OperationRequestBody(string? RequestBodyType, bool IsForm, IEnumerable<OperationParameter> AllParams);

public record OperationSecurityRequirement(
	OperationSecuritySchemeRequirement[] Schemes
);
public record OperationSecuritySchemeRequirement(
	string SchemeName,
	string[] ScopeNames
);

public record OperationResponseHeader(
	string? RawName,
	string ParamName,
	string? Description,
	string DataType,
	// How fromHeaderString reads the value: "string", "number" or "boolean"
	string ValueType,
	bool IsArray,
	bool DataTypeNullable,
	bool Required,
	string? Pattern,
	int? MinLength,
	int? MaxLength,
	decimal? Minimum,
	decimal? Maximum
);
