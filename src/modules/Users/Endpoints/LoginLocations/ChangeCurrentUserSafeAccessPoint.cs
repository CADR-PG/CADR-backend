using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Users.Database;
using Users.Database.Extensions;
using Users.ReadModels;

namespace Users.Endpoints.LoginLocations;

internal readonly record struct ChangeCurrentUserSafeAccessPoint(
	CurrentUser CurrentUser,
	[FromRoute] Guid PointId,
	[FromBody] ChangeCurrentUserSafeAccessPoint.Data Body,
	[FromServices] UsersDbContext DbContext)
{
	public sealed record Data
	{
		public required string Name { get; set; }

		public required double Latitude { get; set; }
		public required double Longitude { get; set; }

		public required double Radius { get; set; }
	};
}

internal sealed class ChangeCurrentUserSafeAccessPointEndpoint : IPutEndpoint
{
	public static EndpointGroup Group => EndpointGroups.LoginLocations;
	public static string Route => "safe-access-points/{pointId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserSafeAccessPointReadModel>()
		.RequireAuthorization()
		.WithDescription("Changes and returns the user safe access point for given ID.");

	public static async Task<IResult> Handle([AsParameters] ChangeCurrentUserSafeAccessPoint request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;
		var data = request.Body;

		var safeAccessPoints = await request.DbContext.UserSafeAccessPoints
			.ForUser(userId)
			.ById(request.PointId)
			.FirstOrDefaultAsync(cancellationToken);

		if (safeAccessPoints is null)
			return new ErrorResult("SafeAccessPointNotFound", $"Safe access point with ID `{safeAccessPoints}` not found.", 404);

		safeAccessPoints.Name = data.Name.Trim();
		safeAccessPoints.Latitude = data.Latitude;
		safeAccessPoints.Longitude = data.Longitude;
		safeAccessPoints.Radius = data.Radius;
		safeAccessPoints.EditedAt = DateTime.UtcNow;

		await request.DbContext.SaveChangesAsync(cancellationToken);
		return Results.Ok(UserSafeAccessPointReadModel.From(safeAccessPoints));
	}
}