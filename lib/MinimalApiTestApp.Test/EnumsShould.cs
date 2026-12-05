using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Moq;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

using static Utilities;

/// <summary>Enums are read and written by their values in the schema, not their C# names</summary>
public class EnumsShould
{
	[Fact]
	public async Task Bind_enum_query_parameters_by_their_schema_values()
	{
		var api = new Mock<Enum.IPlayRockPaperScissorsQueryHandler>();
		api.Setup(a => a.PlayRockPaperScissorsQuery(Enum.Option.Rock, Enum.Option.Scissors, It.IsAny<HttpContext>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Enum.IPlayRockPaperScissorsQueryHandler.PlayRockPaperScissorsQueryResult.Ok(Enum.PlayRockPaperScissorsQueryResponse.Player1));

		await SendAsync(api, client => client.GetAsync("/enum/rock-paper-scissors-query?player1=rock&player2=scissors"),
			VerifyResponse(200, "application/json", "\"player1\""));
	}

	[Fact]
	public async Task Bind_enum_values_that_are_not_valid_identifiers()
	{
		var api = new Mock<Enum.IDifficultQueryStringEnumHandler>();
		api.Setup(a => a.DifficultQueryStringEnum(Enum.DifficultQueryStringEnumEnum.PlayerOne, It.IsAny<HttpContext>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Enum.IDifficultQueryStringEnumHandler.DifficultQueryStringEnumResult.Ok("ok"));

		await SendAsync(api, client => client.GetAsync("/enum/difficult-enum?enum=player%20one"),
			VerifyResponse(200));
	}

	[Theory]
	// The C# name and a number aren't schema values
	[InlineData("Rock")]
	[InlineData("0")]
	[InlineData("lizard")]
	public async Task Reject_values_that_are_not_in_the_enum(string value)
	{
		var api = new Mock<Enum.IPlayRockPaperScissorsQueryHandler>(MockBehavior.Strict);

		await SendAsync(api, client => client.GetAsync($"/enum/rock-paper-scissors-query?player1={value}&player2=rock"),
			VerifyResponse(400));
	}

	[Fact]
	public async Task Bind_enums_in_JSON_bodies_by_their_schema_values()
	{
		var api = new Mock<Enum.IPlayRockPaperScissorsHandler>();
		api.Setup(a => a.PlayRockPaperScissors(new(Enum.Option.Paper, Enum.Option.Rock), It.IsAny<HttpContext>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Enum.IPlayRockPaperScissorsHandler.PlayRockPaperScissorsResult.Ok(Enum.PlayRockPaperScissorsResponse.Player1));

		await SendAsync(api, client => client.PostAsync("/enum/rock-paper-scissors", new StringContent("""{ "player1": "paper", "player2": "rock" }""", Encoding.UTF8, "application/json")),
			VerifyResponse(200, "application/json", "\"player1\""));
	}
}
