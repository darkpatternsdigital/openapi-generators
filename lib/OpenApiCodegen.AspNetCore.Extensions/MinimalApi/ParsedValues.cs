using System;
using System.ComponentModel;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.MinimalApi;

/// <summary>
/// A base64 route, query, header or form value of a generated Minimal API endpoint. Minimal API binds types with a
/// <c>TryParse</c> method, and rejects values it can't parse with 400 Bad Request.
/// </summary>
public sealed class Base64Value : IOpenApiValue
{
	private Base64Value(byte[] bytes) => Bytes = bytes;

#pragma warning disable CA1819 // The decoded value, passed straight to the handler
	public byte[] Bytes { get; }
#pragma warning restore CA1819
	bool IOpenApiValue.HasValue => true;
	object? IOpenApiValue.Value => Bytes;

	public static bool TryParse(string? value, out Base64Value? result)
	{
		try
		{
			result = new Base64Value(Convert.FromBase64String(value ?? ""));
			return value != null;
		}
		catch (FormatException)
		{
			result = null;
			return false;
		}
	}
}

/// <summary>
/// A generated enum's route, query, header or form value of a generated Minimal API endpoint. Generated enums read
/// their schema values through their <see cref="TypeConverter"/>, which Minimal API doesn't use.
/// </summary>
public sealed class EnumValue<T> : IOpenApiValue
	where T : struct
{
	private EnumValue(T value) => Value = value;

	public T Value { get; }
	bool IOpenApiValue.HasValue => true;
	object? IOpenApiValue.Value => Value;

#pragma warning disable CA1000 // Minimal API binds parameters through a static TryParse on their type
	public static bool TryParse(string? value, out EnumValue<T>? result)
#pragma warning restore CA1000
	{
		result = value != null && TypeDescriptor.GetConverter(typeof(T)).ConvertFromInvariantString(value) is T converted
			? new EnumValue<T>(converted)
			: null;
		return result != null;
	}
}
