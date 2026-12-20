using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Friendships;
using Community.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Core.Features.FriendRequests;

internal readonly record struct AcceptFriendRequest(
	CurrentUser CurrentUser,
	[FromRoute] Guid FriendRequestId,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] FriendshipsService FriendshipsService,
	[FromServices] AvatarUrls AvatarUrls
);

internal sealed class AcceptFriendRequestEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.FriendRequests;
	public static string Route => "{friendRequestId:guid}/accept";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<FriendReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`FriendRequestNotFound`");

	public static async Task<IResult> Handle([AsParameters] AcceptFriendRequest request, CancellationToken cancellationToken)
	{
		var (currentUser, friendRequestId, dbContext, friendshipsService, avatarUrls) = request;

		var receiverId = currentUser.Id;

		var friendRequest = await dbContext.FriendRequests
			.Include(x => x.SenderProfile)
			.AsNoTracking()
			.GetIncomingPendingFriendRequest(friendRequestId, receiverId, cancellationToken);

		if (friendRequest is null)
			return new ErrorResult("FriendRequestNotFound", "Friend request does not exist or was cancelled", 404);

		var friendship = await friendshipsService.StartFriendship(friendRequest, cancellationToken);

		return Results.Ok(FriendReadModel.Map(friendRequest.SenderProfile!, friendship.StartedAt, avatarUrls));
	}
}
