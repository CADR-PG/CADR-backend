using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Users.Core.Database;
using Users.Core.Services;

namespace Users.Core.Features;

internal readonly record struct Logout(
	HttpContext HttpContext,
	[FromServices] UsersDbContext DbContext,
	[FromServices] ITokenProvider TokenProvider);

internal sealed class LogoutEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Users;
	public static string Route => "logout";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.WithDescription("Logout current logged in user.");

	public static async Task<IResult> Handle([AsParameters] Logout request, CancellationToken cancellationToken)
	{
		var refreshToken = CookieTokenStorage.GetRefreshToken(request.HttpContext);

		if (refreshToken is not null && await request.TokenProvider.GetTokenIdentifiers(refreshToken) is { } identifiers)
		{
			var user = await request.DbContext.Users
				.Include(x => x.RefreshTokens)
				.FirstAsync(x => x.Id == identifiers.UserId, cancellationToken);

			user.Logout(identifiers.TokenId);
		}

		CookieTokenStorage.ClearTokenCookies(request.HttpContext);

		return Results.NoContent();
	}
}