using Community.Database;
using Community.Database.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Endpoints.FriendRequests;

internal readonly record struct DeclineFriendRequest(
	CurrentUser CurrentUser,
	[FromRoute] Guid FriendRequestId,
	[FromServices] CommunityDbContext DbContext
);

internal sealed class DeclineFriendRequestEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.FriendRequests;
	public static string Route => "{friendRequestId:guid}/decline";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] DeclineFriendRequest request, CancellationToken cancellationToken)
	{
		var (currentUser, friendRequestId, dbContext) = request;

		var receiverId = currentUser.Id;

		var friendRequest = await dbContext.FriendRequests
			.ById(friendRequestId)
			.Incoming(receiverId)
			.Pending()
			.FirstOrDefaultAsync(cancellationToken);

		if (friendRequest is null)
			return Results.NoContent();

		friendRequest.Decline();
		await dbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}
