using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.MinimalApi;

/// <summary>Adds response headers, then executes the result of a generated Minimal API operation</summary>
public sealed class HeadersResult(IResult original, IEnumerable<KeyValuePair<string, string>> headers) : IResult
{
	/// <summary>The result before the response headers are added</summary>
	public IResult Original { get; } = original;

	/// <summary>The response headers this result adds</summary>
	public IEnumerable<KeyValuePair<string, string>> Headers { get; } = headers;

	public Task ExecuteAsync(HttpContext httpContext)
	{
		ArgumentNullException.ThrowIfNull(httpContext);
		foreach (var header in Headers)
			httpContext.Response.Headers[header.Key] = StringValues.Concat(httpContext.Response.Headers[header.Key], header.Value);
		return Original.ExecuteAsync(httpContext);
	}
}

/// <summary>
/// Writes a documented response body of a generated Minimal API operation: a stream as it is (and disposes it), a
/// string as text unless the media type is JSON, and anything else as JSON
/// </summary>
public sealed class BodyResult<T>(int statusCode, string mediaType, T value) : IResult
{
	public async Task ExecuteAsync(HttpContext httpContext)
	{
		ArgumentNullException.ThrowIfNull(httpContext);
		httpContext.Response.StatusCode = statusCode;
		var isJson = mediaType == "application/json" || mediaType == "text/json" || mediaType.EndsWith("+json", StringComparison.Ordinal);
		if (value is Stream stream)
		{
			httpContext.Response.ContentType = mediaType;
			await using (stream)
				await stream.CopyToAsync(httpContext.Response.Body, httpContext.RequestAborted).ConfigureAwait(false);
		}
		else if (value is string text && !isJson)
		{
			httpContext.Response.ContentType = mediaType;
			await httpContext.Response.WriteAsync(text, httpContext.RequestAborted).ConfigureAwait(false);
		}
		else
			await httpContext.Response.WriteAsJsonAsync(value, (JsonSerializerOptions?)null, mediaType, httpContext.RequestAborted).ConfigureAwait(false);
	}
}
