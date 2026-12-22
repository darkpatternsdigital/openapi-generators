using System;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Net.Http;

namespace DarkPatterns.OpenApiCodegen.Json.Extensions;

/// <summary>
/// Formats values for path, query and header parameters and form fields the way OpenAPI expects,
/// independent of the current culture. Used by generated clients and servers.
/// </summary>
public static class ParameterFormatting
{
	public static string? ToParameterString(object? value) =>
		value switch
		{
			null => null,
			string s => s,
			bool b => b ? "true" : "false",
			byte[] bytes => Convert.ToBase64String(bytes),
			// The simple style, the only style OpenAPI allows for headers
			IEnumerable items => string.Join(",", items.Cast<object?>().Select(ToParameterString)),
			DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("O", CultureInfo.InvariantCulture),
			DateTime dateTime => dateTime.ToString("O", CultureInfo.InvariantCulture),
#if NET6_0_OR_GREATER
			DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
#else
			// .NET 6 and 7 use the netstandard2.0 build, which has no DateOnly type to match
			IFormattable date when date.GetType().FullName == "System.DateOnly" => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
#endif
			// Generated enums carry a TypeConverter that writes the OpenAPI value
			Enum => TypeDescriptor.GetConverter(value.GetType()).ConvertToInvariantString(value),
			IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
			_ => TypeDescriptor.GetConverter(value.GetType()).ConvertToInvariantString(value),
		};

	/// <summary>
	/// Reads a value written the way <see cref="ToParameterString"/> writes it, such as a response header.
	/// </summary>
	/// <returns>The value, or the default of <typeparamref name="T"/> when <paramref name="value"/> is null</returns>
	/// <exception cref="FormatException">The value isn't valid for <typeparamref name="T"/></exception>
	public static T FromParameterString<T>(string? value) =>
		value == null ? default! : (T)FromParameterString(value, typeof(T))!;

	/// <summary>
	/// Reads a response header with <see cref="FromParameterString{T}(string?)"/>, joining repeated values with commas.
	/// </summary>
	/// <returns>The value, or the default of <typeparamref name="T"/> when the response doesn't have the header</returns>
	/// <exception cref="FormatException">The value isn't valid for <typeparamref name="T"/></exception>
	public static T FromResponseHeader<T>(HttpResponseMessage response, string name) =>
		FromParameterString<T>(
			response.Headers.TryGetValues(name, out var values) || (response.Content?.Headers.TryGetValues(name, out values) ?? false)
				? string.Join(",", values)
				: null);

	private static object? FromParameterString(string value, Type type)
	{
		var valueType = Nullable.GetUnderlyingType(type) ?? type;
		if (valueType == typeof(string) || valueType == typeof(object))
			return value;
		if (valueType == typeof(byte[]))
			return Convert.FromBase64String(value);
#if NET6_0_OR_GREATER
		if (valueType == typeof(DateOnly))
			return DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
#else
		// .NET 6 has no TypeConverter for DateOnly
		if (valueType.FullName == "System.DateOnly")
			return valueType.GetMethod("ParseExact", [typeof(string), typeof(string), typeof(IFormatProvider), typeof(DateTimeStyles)])!
				.Invoke(null, [value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None]);
#endif
		if (ItemType(valueType) is Type itemType)
		{
			string[] parts = value.Length == 0 ? [] : value.Split(',');
			var result = Array.CreateInstance(itemType, parts.Length);
			for (var i = 0; i < parts.Length; i++)
				result.SetValue(FromParameterString(parts[i].Trim(), itemType), i);
			return result;
		}
		try
		{
			// Generated enums carry a TypeConverter that reads the OpenAPI value
			return TypeDescriptor.GetConverter(valueType).ConvertFromInvariantString(value);
		}
		catch (Exception ex) when (ex is not FormatException)
		{
			// Converters wrap parse failures in a plain Exception
			throw new FormatException(ex.Message, ex);
		}
	}

	// Generated code types arrays as IEnumerable<T>, which an array of T satisfies
	private static Type? ItemType(Type type) =>
		type.IsArray ? type.GetElementType()
		: type.IsGenericType && type.GetGenericArguments().Length == 1 && typeof(IEnumerable).IsAssignableFrom(type) ? type.GetGenericArguments()[0]
		: null;
}
