using Community.Core;
using Community.Core.Features.UserSettings;
using Community.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using System.Security.Claims;

namespace Community.Tests.Integration;

public sealed class EndpointBindingTests(PostgresFixture postgres) : IntegrationTest(postgres)
{
	[Fact]
	public async Task MappedEndpointBindsCurrentUserAndScopedServices()
	{
		var userId = await Host.CreateUser("alice");
		await using var app = WebApplication.Create();
		new CommunityModule().MapEndpoints(app);

		var endpoint = ((IEndpointRouteBuilder)app).DataSources
			.SelectMany(source => source.Endpoints)
			.Single(endpoint => endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary == nameof(GetUserSettings));

		await Host.Run(async services =>
		{
			var context = new DefaultHttpContext
			{
				RequestServices = services,
				User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId.Value.ToString())]))
			};
			context.Response.Body = new MemoryStream();
			await endpoint.RequestDelegate!(context);

			Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
			Assert.NotEqual(0, context.Response.Body.Length);
		});
	}
}
