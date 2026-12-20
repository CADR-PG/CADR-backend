using Community.Core.Database;
using Community.Core.Database.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Core.Features.FriendRequests;

internal readonly record struct DeclineFriendRequest(
	CurrentUser CurrentUser,
	[FromRoute] Guid FriendRequestId,
	[FromServices] CommunityDbContext DbContext
);

internal sealed class DeclineFriendRequestEndpoint : IEndpointV2
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost(EndpointGroups.FriendRequests, "{friendRequestId:guid}/decline", Handle)
		.Produces(204)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] DeclineFriendRequest request, CancellationToken cancellationToken)
	{
		var (currentUser, friendRequestId, dbContext) = request;

		var receiverId = currentUser.Id;

		var friendRequest = await dbContext.FriendRequests
			.GetIncomingPendingFriendRequest(friendRequestId, receiverId, cancellationToken);

		if (friendRequest is null)
			return Results.NoContent();

		friendRequest.Decline();
		await dbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}
