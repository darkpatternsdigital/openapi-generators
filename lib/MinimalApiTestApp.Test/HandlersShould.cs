using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

using static Utilities;

/// <summary>Each operation's handler interface is resolved per request, and receives the request's context</summary>
public class HandlersShould
{
	[Fact]
	public async Task Answer_501_when_an_operation_has_no_handler()
	{
		await SendAsync([], client => client.SendAsync(new HttpRequestMessage(HttpMethod.Trace, "/http-trace/items")),
			VerifyResponse(501));
	}

	[Fact]
	public async Task Receive_the_request_context_and_its_cancellation()
	{
		string? receivedPath = null;
		var receivedRequestAborted = false;
		var handler = new Mock<HttpTrace.ITraceItemsHandler>();
		handler.Setup(h => h.TraceItems(It.IsAny<HttpContext>(), It.IsAny<CancellationToken>()))
			.Callback((HttpContext context, CancellationToken token) => (receivedPath, receivedRequestAborted) = (context.Request.Path.Value, token == context.RequestAborted))
			.ReturnsAsync(HttpTrace.ITraceItemsHandler.TraceItemsResult.Ok("traced"));

		await SendAsync(handler, client => client.SendAsync(new HttpRequestMessage(HttpMethod.Trace, "/http-trace/items")),
			VerifyResponse(200));

		Assert.Equal("/http-trace/items", receivedPath);
		Assert.True(receivedRequestAborted);
	}

	[Fact]
	public void Report_every_unregistered_handler_when_required()
	{
		var app = WebApplication.CreateBuilder().Build();

		var error = Assert.Throws<InvalidOperationException>(() => HttpMethods.HttpMethodsApiEndpoints.RequireHttpMethodsApiHandlers(app));

		Assert.Contains("IGetItemHandler", error.Message, StringComparison.Ordinal);
		Assert.Contains("IOptionsItemHandler", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void Pass_the_check_when_every_handler_is_registered()
	{
		var builder = WebApplication.CreateBuilder();
		builder.Services.AddScoped(_ => Mock.Of<HttpTrace.ITraceItemsHandler>());
		var app = builder.Build();

		HttpTrace.HttpTraceApiEndpoints.RequireHttpTraceApiHandlers(app);
	}
}
