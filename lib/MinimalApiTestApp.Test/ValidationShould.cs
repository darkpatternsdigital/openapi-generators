using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.OpenApiCodegen.Json.Extensions;
using DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp.Validation;
using Microsoft.AspNetCore.Http;
using Moq;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

using static Utilities;

/// <summary>
/// On .NET 11, requests are validated against their schemas through Microsoft.Extensions.Validation, with the
/// test app's AddOpenApiValidation(), and invalid ones get 400 without calling the handler. .NET 10 has no validation.
/// </summary>
public class ValidationShould
{
	private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

#if NET11_0_OR_GREATER
	private const bool Validates = true;
#else
	// .NET 10 has no validation, so the handler answers
	private const bool Validates = false;
#endif
	private const int Invalid = Validates ? 400 : 204;

	[Theory]
	[InlineData("multipleOfFive=10", 204)]
	[InlineData("atLeastOne=1", 204)]
	[InlineData("atMostTen=10", 204)]
	[InlineData("exclusive=1", 204)]
	[InlineData("exclusive=9", 204)]
	[InlineData("", 204)]
	[InlineData("multipleOfFive=7", Invalid)]
	[InlineData("atLeastOne=0", Invalid)]
	[InlineData("atMostTen=11", Invalid)]
	[InlineData("exclusive=0", Invalid)]
	[InlineData("exclusive=10", Invalid)]
	public async Task Validate_parameters(string query, int expectedStatusCode)
	{
		var api = new Mock<IGetNumbersHandler>();
		api.Setup(a => a.GetNumbers(It.IsAny<IOptional<int>>(), It.IsAny<IOptional<int>>(), It.IsAny<IOptional<int>>(), It.IsAny<IOptional<int>>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(IGetNumbersHandler.GetNumbersResult.NoContent());

		await SendAsync(api, client => client.GetAsync("/validation/numbers?" + query), VerifyResponse(expectedStatusCode));
	}

	[Theory]
	[InlineData("5", true)]
	[InlineData("0", false)]
	[InlineData("10001", false)]
	public async Task Validate_required_parameters(string id, bool valid)
	{
		var api = new Mock<ValidationMinMax.IGetColorHandler>();
		api.Setup(a => a.GetColor(It.IsAny<long>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>())).ReturnsAsync(ValidationMinMax.IGetColorHandler.GetColorResult.Ok("red"));

		await SendAsync(api, client => client.GetAsync("/validation-min-max/colors?id=" + id), VerifyResponse(valid || !Validates ? 200 : 400));
	}

	[Theory]
	[InlineData("""["a","b"]""", 204)]
	[InlineData("[]", Invalid)]
	[InlineData("""["a","b","c","d"]""", Invalid)]
	[InlineData("""["a","a"]""", Invalid)]
	public async Task Validate_array_bodies(string json, int expectedStatusCode)
	{
		var api = new Mock<IPostArrayHandler>();
		api.Setup(a => a.PostArray(It.IsAny<IEnumerable<string>>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>())).ReturnsAsync(IPostArrayHandler.PostArrayResult.NoContent());

		await SendAsync(api, client => client.PostAsync("/validation/arrays", Json(json)), VerifyResponse(expectedStatusCode));
	}

	[Theory]
	[InlineData("""{"a":"1"}""", 204)]
	[InlineData("{}", Invalid)]
	[InlineData("""{"a":"1","b":"2","c":"3"}""", Invalid)]
	public async Task Validate_object_bodies(string json, int expectedStatusCode)
	{
		var api = new Mock<IPostObjectHandler>();
		api.Setup(a => a.PostObject(It.IsAny<Dictionary<string, string>>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>())).ReturnsAsync(IPostObjectHandler.PostObjectResult.NoContent());

		await SendAsync(api, client => client.PostAsync("/validation/objects", Json(json)), VerifyResponse(expectedStatusCode));
	}

	[Theory]
	[InlineData("""{"multipleOfFive":5,"atLeastOne":1,"atMostTen":10,"tags":["a"]}""", 204)]
	[InlineData("""{"multipleOfFive":7,"atLeastOne":1,"atMostTen":10,"tags":["a"]}""", Invalid)]
	[InlineData("""{"multipleOfFive":5,"atLeastOne":0,"atMostTen":10,"tags":["a"]}""", Invalid)]
	[InlineData("""{"multipleOfFive":5,"atLeastOne":1,"atMostTen":11,"tags":["a"]}""", Invalid)]
	[InlineData("""{"multipleOfFive":5,"atLeastOne":1,"atMostTen":10,"tags":[]}""", Invalid)]
	[InlineData("""{"multipleOfFive":5,"atLeastOne":1,"atMostTen":10,"tags":["a","b","c"]}""", Invalid)]
	public async Task Validate_model_properties(string json, int expectedStatusCode)
	{
		var api = new Mock<IPostPropertiesHandler>();
		api.Setup(a => a.PostProperties(It.IsAny<Measurements>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>())).ReturnsAsync(IPostPropertiesHandler.PostPropertiesResult.NoContent());

		await SendAsync(api, client => client.PostAsync("/validation/properties", Json(json)), VerifyResponse(expectedStatusCode));
	}

	[Theory]
	[InlineData("{}", 204)]
	[InlineData("""{"name":"abc","code":"ABC","count":5}""", 204)]
	[InlineData("""{"name":"a"}""", Invalid)]
	[InlineData("""{"code":"abc"}""", Invalid)]
	[InlineData("""{"count":11}""", Invalid)]
	public async Task Validate_optional_model_properties(string json, int expectedStatusCode)
	{
		var api = new Mock<ValidationOptional.IPostJsonHandler>();
		api.Setup(a => a.PostJson(It.IsAny<ValidationOptional.OptionalValues>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>())).ReturnsAsync(ValidationOptional.IPostJsonHandler.PostJsonResult.NoContent());

		await SendAsync(api, client => client.PostAsync("/validation-optional/json", Json(json)), VerifyResponse(expectedStatusCode));
	}

	[Theory]
	[InlineData("", 204)]
	[InlineData("abc", 204)]
	[InlineData("a", Invalid)]
	public async Task Validate_optional_form_fields_and_treat_empty_ones_as_missing(string name, int expectedStatusCode)
	{
		var api = new Mock<ValidationOptional.IPostFormHandler>();
		api.Setup(a => a.PostForm(It.IsAny<IOptional<string>>(), It.IsAny<IOptional<string>>(), It.IsAny<IOptional<int>>(), It.IsAny<IOptional<string?>>(), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(ValidationOptional.IPostFormHandler.PostFormResult.NoContent());

		await SendAsync(api, client => client.PostAsync("/validation-optional/form", new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = name })), VerifyResponse(expectedStatusCode));
	}

#if NET11_0_OR_GREATER
	[Fact]
	public async Task Report_each_invalid_property_by_its_JSON_name()
	{
		var api = new Mock<IPostPropertiesHandler>(MockBehavior.Strict);

		await SendAsync(api, client => client.PostAsync("/validation/properties", Json("""{"multipleOfFive":7,"atLeastOne":0,"atMostTen":10,"tags":["a"]}""")), async response =>
		{
			Assert.Equal(400, (int)response.StatusCode);
			var errors = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["errors"]!.AsObject();
			Assert.Equal(["atLeastOne", "multipleOfFive"], [.. System.Linq.Enumerable.Order(System.Linq.Enumerable.Select(errors, e => e.Key))]);
		});
	}
#endif
}
