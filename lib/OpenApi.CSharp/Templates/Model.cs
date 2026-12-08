using System.Globalization;
using DarkPatterns.OpenApiCodegen.Handlebars.Templates;

namespace DarkPatterns.OpenApi.CSharp.Templates;

public record ModelTemplate<TModel>(
	PartialHeader Header,

	string PackageName,
	string SourceSchemaId,

	TModel Model
) where TModel : Model;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1724:Type names should not match namespaces")]
public record Model(
	string? Description,
	string ClassName
);

public record EnumModel(
	string? Description,
	string ClassName,
	bool IsString,
	EnumVar[] EnumVars
) : Model(Description, ClassName);

public record TypeUnionModel(
	string? Description,
	string ClassName,
	bool AllowAnyOf,
	string? DiscriminatorProperty,
	TypeUnionEntry[] TypeEntries,
	bool UseJsonUnion = false,
	// Generates validation for the Minimal API output, which validates the case that is set
	bool OpenApiValidation = false
) : Model(Description, ClassName);

public record TypeUnionEntry(
	string TypeName,
	string Identifier,
	string? DiscriminatorValue
);

public record EnumVar(
	string Name,
	string Value
);

[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1724:Type names should not match namespaces")]
public record ObjectModel(
	string? Description,
	string ClassName,
	string? Parent,
	ModelVar[] Vars,
	// Generates validation for the Minimal API output (Microsoft.Extensions.Validation, .NET 11+)
	bool OpenApiValidation = false
) : Model(Description, ClassName);

public record ModelVar(
	string BaseName,
	string DataType,
	bool Nullable,
	bool IsContainer,
	string Name,
	bool Required,
	bool Optional,
	string? Pattern,
	int? MinLength,
	int? MaxLength,
	decimal? Minimum,
	decimal? Maximum,
	bool ExclusiveMinimum,
	bool ExclusiveMaximum,
	decimal? MultipleOf,
	bool UniqueItems,
	int? MinProperties,
	int? MaxProperties
)
{
	// Properties the Minimal API validation checks: with constraints, collections, and other generated types, whose models it validates too
	public bool HasValidationAttributes => Pattern != null || HasMinLength || HasMaxLength || HasMinimum || HasMaximum || MultipleOf.HasValue || UniqueItems || HasMinProperties || HasMaxProperties;
	public bool IsValidated => HasValidationAttributes || IsContainer || (DataType.StartsWith("global::", System.StringComparison.Ordinal) && (!DataType.StartsWith("global::System.", System.StringComparison.Ordinal) || DataType.StartsWith("global::System.Collections.", System.StringComparison.Ordinal)));

	public bool HasMinLength => MinLength.HasValue;
	public bool HasMaxLength => MaxLength.HasValue;

	public bool HasMinimum => Minimum.HasValue;
	public bool HasMaximum => Maximum.HasValue;
	// Inclusive ranges with both bounds use [Range]; others use the Json.Extensions [Minimum] and [Maximum]
	public bool HasRange => HasMinimum && HasMaximum && !ExclusiveMinimum && !ExclusiveMaximum;
	// [Range] bounds, invariant so a decimal point is written whatever the build machine's culture
	public string? RangeMinimumText => HasRange ? Minimum?.ToString(CultureInfo.InvariantCulture) : null;
	public string? RangeMaximumText => HasRange ? Maximum?.ToString(CultureInfo.InvariantCulture) : null;
	public string? MinimumText => HasRange ? null : Minimum?.ToString(CultureInfo.InvariantCulture);
	public string? MaximumText => HasRange ? null : Maximum?.ToString(CultureInfo.InvariantCulture);

	public string? MultipleOfText => MultipleOf?.ToString(CultureInfo.InvariantCulture);
	public bool HasMinProperties => MinProperties.HasValue;
	public bool HasMaxProperties => MaxProperties.HasValue;
}
