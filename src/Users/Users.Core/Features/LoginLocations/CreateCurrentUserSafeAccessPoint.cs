using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Users.Core.Database;
using Users.Core.Entities;
using Users.Core.ReadModels;

namespace Users.Core.Features.LoginLocations;

internal readonly record struct CreateCurrentUserSafeAccessPoint(
	CurrentUser CurrentUser,
	[FromBody] CreateCurrentUserSafeAccessPoint.Data Body,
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

internal sealed class CreateCurrentUserSafeAccessPointEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.LoginLocations;
	public static string Route => "safe-access-points";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserSafeAccessPointReadModel>(201)
		.ProducesError(400, $"`SafeAccessPointsLimitReached` (max. 5)")
		.ProducesError(409, $"`SafeAccessPointAlreadyExists`")
		.RequireAuthorization()
		.WithDescription("Changes and returns the user safe access point for given ID.");

	public static async Task<IResult> Handle([AsParameters] CreateCurrentUserSafeAccessPoint request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;
		var data = request.Body;

		var safeAccessPointsCount = await request.DbContext.UserSafeAccessPoints
			.Where(x => x.UserId == userId)
			.CountAsync(cancellationToken);

		if (safeAccessPointsCount >= 5)
			return new ErrorResult("SafeAccessPointLimitReached", $"The maximum number of safe access points is 5.");

		var safeAccessPointsWithGivenNameExists = await request.DbContext.UserSafeAccessPoints
			.AnyAsync(x => x.UserId == userId && x.Name == data.Name, cancellationToken);

		if (safeAccessPointsWithGivenNameExists)
			return new ErrorResult("SafeAccessPointLimitReached", $"Safe access point with given name `{data.Name}` already exists.", 409);

		var safeAccessPoints = new UserSafeAccessPoint
		{
			Id = Guid.NewGuid(),
			UserId = userId,
			Name = data.Name.Trim(),
			CreatedAt = DateTime.UtcNow,
			EditedAt = null,
			Latitude = data.Latitude,
			Longitude = data.Longitude,
			Radius = data.Radius
		};

		request.DbContext.UserSafeAccessPoints.Add(safeAccessPoints);
		await request.DbContext.SaveChangesAsync(cancellationToken);
		return Results.Created($"safe-access-points/{safeAccessPoints.Id}", UserSafeAccessPointReadModel.From(safeAccessPoints));
	}
}