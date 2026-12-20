using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Users.Core.Database;

namespace Users.Core.Features.LoginLocations;

internal readonly record struct DeleteCurrentUserSafeAccessPoint(
	CurrentUser CurrentUser,
	[FromRoute] Guid PointId,
	[FromServices] UsersDbContext DbContext);

internal sealed class DeleteCurrentUserSafeAccessPointEndpoint : IDeleteEndpoint
{
	public static EndpointGroup Group => EndpointGroups.LoginLocations;
	public static string Route => "safe-access-points/{pointId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.RequireAuthorization()
		.WithDescription("Deletes the user safe access point.");

	public static async Task<IResult> Handle([AsParameters] DeleteCurrentUserSafeAccessPoint request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;

		await request.DbContext.UserSafeAccessPoints
			.Where(x => x.UserId == userId && x.Id == request.PointId)
			.ExecuteDeleteAsync(cancellationToken);

		return Results.NoContent();
	}
}