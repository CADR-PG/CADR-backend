using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.Friendships;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Core.Features.FriendRequests;

internal readonly record struct CancelFriendRequest(
	CurrentUser CurrentUser,
	[FromRoute] Guid FriendRequestId,
	[FromServices] CommunityDbContext DbContext
);

internal sealed class CancelFriendRequestEndpoint : IEndpointV2
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost(EndpointGroups.FriendRequests, "{friendRequestId:guid}/cancel", Handle)
		.Produces(204)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] CancelFriendRequest request, CancellationToken cancellationToken)
	{
		var (currentUser, friendRequestId, dbContext) = request;

		var senderId = currentUser.Id;

		var pendingFriendRequest = await dbContext.FriendRequests
			.GetOutgoingPendingFriendRequest(friendRequestId, senderId, cancellationToken);

		if (pendingFriendRequest is null)
			return Results.NoContent();

		pendingFriendRequest.Cancel();
		await dbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}
