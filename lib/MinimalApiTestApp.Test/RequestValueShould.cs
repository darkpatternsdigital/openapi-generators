using System;
using System.Reflection;
using System.Threading.Tasks;
using DarkPatterns.OpenApiCodegen.AspNetCore.Extensions.MinimalApi;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

/// <summary>RequestValue in DarkPatterns.OpenApiCodegen.AspNetCore.Extensions, bound as Minimal API binds it</summary>
public class RequestValueShould
{
	private static ParameterInfo Parameter(string name) =>
		Array.Find(typeof(RequestValueShould).GetMethod(nameof(Handler), BindingFlags.NonPublic | BindingFlags.Static)!.GetParameters(), p => p.Name == name)!;

	private static void Handler(
		[FromQueryValue(Name = "page-size")] RequestValue<int> pageSize,
		[FromHeaderValue(Name = "X-Tag")] RequestValue<string[]> tags,
		[FromCookieValue] RequestValue<string> session,
		[FromCookieValue(Required = true)] RequestValue<string> token,
		RequestValue<string> unmarked)
	{
		GC.KeepAlive((pageSize, tags, session, token, unmarked));
	}

	[Fact]
	public async Task Read_each_source_by_its_name()
	{
		var context = new DefaultHttpContext();
		context.Request.QueryString = new QueryString("?page-size=10");
		context.Request.Headers["X-Tag"] = new[] { "a", "b" };

		Assert.Equal(10, (await RequestValue<int>.BindAsync(context, Parameter("pageSize")))!.Value);
		Assert.Equal(["a", "b"], (await RequestValue<string[]>.BindAsync(context, Parameter("tags")))!.Value);
	}

	[Fact]
	public async Task Read_by_the_parameter_name_without_a_Name()
	{
		var context = new DefaultHttpContext();
		context.Request.Headers.Cookie = "session=abc";

		Assert.Equal("abc", (await RequestValue<string>.BindAsync(context, Parameter("session")))!.Value);
	}

	[Fact]
	public async Task Have_no_value_when_an_optional_value_is_missing_and_bind_null_when_a_required_one_is()
	{
		var context = new DefaultHttpContext();

		Assert.False((await RequestValue<string>.BindAsync(context, Parameter("session")))!.HasValue);
		Assert.Null(await RequestValue<string>.BindAsync(context, Parameter("token")));
	}

	[Fact]
	public async Task Explain_a_parameter_without_a_source()
	{
		var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RequestValue<string>.BindAsync(new DefaultHttpContext(), Parameter("unmarked")).AsTask());

		Assert.Contains("unmarked", error.Message, StringComparison.Ordinal);
	}
}
