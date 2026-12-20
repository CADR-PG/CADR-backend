using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Users.Core.Database;
using Users.Core.Entities;
using Users.Core.ReadModels;

namespace Users.Core.Features.LoginLocations;

internal readonly record struct GetCurrentUserLocationLogs(
	CurrentUser CurrentUser,
	[FromServices] UsersDbContext DbContext);

internal sealed class GetCurrentUserLocationLogsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.LoginLocations;
	public static string Route => "location-logs";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserLocationLogsReadModel>()
		.RequireAuthorization()
		.WithDescription($"Returns user login locations. Returns `{nameof(UserLocationLogsReadModel)}` on success.");

	public static async Task<IResult> Handle([AsParameters] GetCurrentUserLocationLogs request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;

		var logs = await request.DbContext.UserLocationLogs
			.Where(ull => ull.UserId == userId)
			.OrderByDescending(ull => ull.OccuredAt)
			.ToListAsync(cancellationToken);

		var entries = logs.Select((ull, i) =>
		{
			var distanceKm = i == 0 ? 0 : UserLocationLog.CalculateDistanceKm(logs[i - 1], ull);
			var isDistanceIssue = i != 0 && UserLocationLog.IsDistanceIssue(logs[i - 1], ull, distanceKm);

			return new UserLocationLogsReadModel.Entry
			{
				AuthenticationType = ull.AuthenticationType,
				OccuredAt = ull.OccuredAt,
				IpAddress = ull.IpAddress,
				Latitude = ull.Latitude,
				Longitude = ull.Longitude,
				Country = ull.Country,
				City = ull.City,
				DistanceFromLastLocationKm = distanceKm,
				IsDistanceIssue = isDistanceIssue
			};
		});

		return Results.Ok(new UserLocationLogsReadModel { Logs = entries });
	}
}