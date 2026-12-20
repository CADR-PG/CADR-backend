using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Users.Core.Database;
using Users.Core.ReadModels;

namespace Users.Core.Features.LoginLocations;

internal readonly record struct GetCurrentUserSafeAccessPoint(
	CurrentUser CurrentUser,
	[FromRoute] Guid PointId,
	[FromServices] UsersDbContext DbContext);

internal sealed class GetCurrentUserSafeAccessPointEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.LoginLocations;
	public static string Route => "safe-access-points/{pointId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserSafeAccessPointReadModel>()
		.RequireAuthorization()
		.ProducesError(404, $"`SafeAccessPointNotFound`")
		.WithDescription($"Returns user safe access point for given ID");

	public static async Task<IResult> Handle([AsParameters] GetCurrentUserSafeAccessPoint request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;

		var safeAccessPoints = await request.DbContext.UserSafeAccessPoints
			.Where(x => x.UserId == userId && x.Id == request.PointId)
			.FirstOrDefaultAsync(cancellationToken);

		return safeAccessPoints is null
			? new ErrorResult("SafeAccessPointNotFound", $"Safe access point with ID `{safeAccessPoints}` not found.", 404)
			: Results.Ok(UserSafeAccessPointReadModel.From(safeAccessPoints));
	}
}