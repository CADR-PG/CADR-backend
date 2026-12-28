using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Users.Clients.IpApi;
using Users.Contracts.ReadModels;
using Users.Database;
using Users.Database.Extensions;
using Users.ReadModels;
using Users.Services;

namespace Users.Endpoints;

internal readonly record struct Refresh(
	HttpContext HttpContext,
	[FromServices] UsersDbContext DbContext,
	[FromServices] ITokenProvider TokenProvider,
	[FromServices] IIpApiClient IpApiClient);

internal sealed class RefreshEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "refresh";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserReadModel>()
		.ProducesError(400, $"`{nameof(Errors.InvalidRefreshCredentialsError)}`")
		.WithDescription($"Refresh current user access. Returns `{nameof(UserReadModel)}` on success.");

	public static async Task<IResult> Handle([AsParameters] Refresh request, CancellationToken cancellationToken)
	{
		var refreshToken = request.HttpContext.GetClientIpAddress();
		if (await request.TokenProvider.GetTokenIdentifiers(refreshToken) is not { } identifiers)
			return Errors.InvalidRefreshCredentialsError;

		var user = await request.DbContext.Users
			.Include(x => x.RefreshTokens)
			.Include(x => x.UserLocationLogs)
			.ById(identifiers.UserId)
			.FirstAsync(cancellationToken);

		var ipAddress = request.HttpContext.Connection.RemoteIpAddress!.ToString();
		var ipAddressLocation = await request.IpApiClient.GetIpAddressGeolocationData(ipAddress);

		var refreshedUserTokens = request.TokenProvider.Generate(user);
		user.Refresh(identifiers.TokenId, refreshedUserTokens, ipAddressLocation);
		await request.DbContext.SaveChangesAsync(cancellationToken);

		CookieTokenStorage.ClearTokenCookies(request.HttpContext);

		var readModel = user.ToReadModel();
		return Results.Ok(readModel);
	}
}