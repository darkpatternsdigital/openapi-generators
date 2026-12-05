using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.MinimalApi;

/// <summary>Where <see cref="RequestValue{T}"/> reads a parameter from: the query, a header, or a cookie</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public abstract class FromRequestValueAttribute : Attribute
{
	private protected FromRequestValueAttribute() { }

	/// <summary>The name of the value in the request; the parameter's name when not set</summary>
	public string? Name { get; set; }

	/// <summary>
	/// A required value that is missing binds null, which Minimal API rejects with 400 Bad Request. An optional value
	/// that is missing or empty has no value.
	/// </summary>
	public bool Required { get; set; }

	internal abstract StringValues GetValues(HttpRequest request, string name);
}

/// <summary>Binds a <see cref="RequestValue{T}"/> parameter from the query string, as MVC's <c>[FromQuery]</c> does</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromQueryValueAttribute : FromRequestValueAttribute
{
	internal override StringValues GetValues(HttpRequest request, string name) => request.Query[name];
}

/// <summary>Binds a <see cref="RequestValue{T}"/> parameter from a request header, as MVC's <c>[FromHeader]</c> does</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromHeaderValueAttribute : FromRequestValueAttribute
{
	internal override StringValues GetValues(HttpRequest request, string name) => request.Headers[name];
}

/// <summary>Binds a <see cref="RequestValue{T}"/> parameter from a cookie, which neither MVC nor Minimal API binds</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromCookieValueAttribute : FromRequestValueAttribute
{
	internal override StringValues GetValues(HttpRequest request, string name) =>
		request.Cookies.TryGetValue(name, out var cookie) ? new StringValues(cookie) : StringValues.Empty;
}

/// <summary>
/// A query, header or cookie value of a generated Minimal API endpoint, read from where its
/// <see cref="FromRequestValueAttribute"/> says and converted as MVC's model binding does. Minimal API binds no
/// cookies, and rejects empty query and header values even when they're optional.
/// </summary>
public sealed class RequestValue<T> : IOpenApiValue
{
	private RequestValue(bool hasValue, T value)
	{
		HasValue = hasValue;
		Value = value;
	}

	/// <summary>False for an optional value that is missing or empty</summary>
	public bool HasValue { get; }
	public T Value { get; }
	object? IOpenApiValue.Value => Value;

#pragma warning disable CA1000 // Minimal API binds parameters through a static BindAsync on their type
	public static ValueTask<RequestValue<T>?> BindAsync(HttpContext context, ParameterInfo parameter)
#pragma warning restore CA1000
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(parameter);
		var attribute = parameter.GetCustomAttribute<FromRequestValueAttribute>()
			?? throw new InvalidOperationException($"Parameter '{parameter.Name}' needs [FromQueryValue], [FromHeaderValue] or [FromCookieValue] to bind a {nameof(RequestValue<T>)}.");
		var values = attribute.GetValues(context.Request, attribute.Name ?? parameter.Name!);
		if (values.Count == 0 || (!attribute.Required && StringValues.IsNullOrEmpty(values)))
			return new(attribute.Required ? null : new RequestValue<T>(false, default!));
		return new(TryConvert(values, out var value) ? new RequestValue<T>(true, value) : null);
	}

	private static bool TryConvert(StringValues values, out T value)
	{
		value = default!;
		var type = typeof(T);
		var elementType = type.IsArray ? type.GetElementType()
			: type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? type.GetGenericArguments()[0]
			: null;
		if (elementType != null && elementType != typeof(byte))
		{
			var array = Array.CreateInstance(elementType, values.Count);
			for (var i = 0; i < values.Count; i++)
			{
				if (!TryConvertOne(values[i] ?? "", elementType, out var item))
					return false;
				array.SetValue(item, i);
			}
			value = (T)(object)array;
			return true;
		}
		if (!TryConvertOne(values[0] ?? "", type, out var single) || single is not T converted)
			return false;
		value = converted;
		return true;
	}

	private static bool TryConvertOne(string text, Type type, out object? value)
	{
		try
		{
			value = type == typeof(byte[])
				? Convert.FromBase64String(text)
				: TypeDescriptor.GetConverter(type).ConvertFromInvariantString(text);
			return value != null;
		}
#pragma warning disable CA1031 // A value that can't be converted is a bad request, whatever the converter throws
		catch (Exception)
#pragma warning restore CA1031
		{
			value = null;
			return false;
		}
	}
}
