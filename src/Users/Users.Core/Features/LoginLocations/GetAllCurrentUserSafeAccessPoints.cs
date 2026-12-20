using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Users.Core.Database;
using Users.Core.ReadModels;

namespace Users.Core.Features.LoginLocations;

internal readonly record struct GetAllCurrentUserSafeAccessPoints(
	CurrentUser CurrentUser,
	[FromServices] UsersDbContext DbContext);

internal sealed class GetAllCurrentUserSafeAccessPointsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.LoginLocations;
	public static string Route => "safe-access-points";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<Listed<UserSafeAccessPointReadModel>>()
		.RequireAuthorization()
		.ProducesError(400, $"`{nameof(Errors.InvalidRefreshCredentialsError)}`")
		.WithDescription($"Returns all user safe access points (max. 10).");

	public static async Task<IResult> Handle([AsParameters] GetAllCurrentUserSafeAccessPoints request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;

		var safeAccessPoints = await request.DbContext.UserSafeAccessPoints
			.Where(x => x.UserId == userId)
			.OrderByDescending(x => x.CreatedAt)
			.ToListAsync(cancellationToken);

		return Results.Ok(Listed.From(safeAccessPoints));
	}
}