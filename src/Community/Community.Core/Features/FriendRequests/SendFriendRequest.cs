using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.Friendships;
using Community.Core.Models.Friendships;
using Community.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.ValueObjects;
using System.ComponentModel.DataAnnotations;

namespace Community.Core.Features.FriendRequests;

internal readonly record struct SendFriendRequest(
	CurrentUser CurrentUser,
	SendFriendRequest.Body Payload,
	[FromServices] FriendshipsService FriendshipsService,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider,
	[FromServices] AvatarUrls AvatarUrls
)
{
	internal sealed record Body([property: Required] UserId? ReceiverId);
}

internal sealed class SendFriendRequestEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.FriendRequests;
	public static string Route => "send";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<SendFriendRequest.Body>()
		.Produces<OutgoingFriendRequestReadModel>()
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`, `InvalidFriendRequest`, `ProfileNotFound`, `FriendRequest.AttemptsExceeded`")
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] SendFriendRequest request, CancellationToken cancellationToken)
	{
		var (currentUser, payload, friendshipsService, dbContext, timeProvider, avatarUrls) = request;

		var senderId = currentUser.Id;
		var receiverId = payload.ReceiverId!.Value;

		if (senderId == receiverId)
			return new ErrorResult("InvalidFriendRequest", "Invalid friend request.");

		var receiverProfile = await dbContext.UserProfiles
			.AsNoTracking()
			.FirstOrDefaultAsync(profile => profile.UserId == receiverId, cancellationToken);

		var isBlocked = await dbContext.UserBlocks.Between(senderId, receiverId).AnyAsync(cancellationToken);

		if (receiverProfile is null || isBlocked)
			return new ErrorResult("ProfileNotFound", "No public profile was found for the specified user ID.");

		var (lowerUserId, higherUserId) = UserId.GetLowerAndHigherUserId(senderId, receiverId);

		var friendshipExists = await dbContext.Friendships
			.AnyAsync(friendship => friendship.LowerUserId == lowerUserId && friendship.HigherUserId == higherUserId, cancellationToken);

		if (friendshipExists)
			return Results.Ok(OutgoingFriendRequestReadModel.Accepted(receiverProfile, avatarUrls));

		var receiverPendingRequestExists = await dbContext.FriendRequests
			.AnyAsync(friendRequest => friendRequest.SenderId == receiverId
									   && friendRequest.ReceiverId == senderId
									   && friendRequest.Status == FriendRequestStatus.Pending,
				cancellationToken);

		if (receiverPendingRequestExists)
		{
			await friendshipsService.StartFriendship(senderId, receiverId, cancellationToken);
			return Results.Ok(OutgoingFriendRequestReadModel.Accepted(receiverProfile, avatarUrls));
		}

		var senderFriendRequest = await dbContext.FriendRequests
			.SingleOrDefaultAsync(friendRequest => friendRequest.SenderId == senderId && friendRequest.ReceiverId == receiverId, cancellationToken);

		if (senderFriendRequest is null)
		{
			senderFriendRequest = FriendRequest.CreateSent(senderId, receiverId, timeProvider);
			await dbContext.AddAsync(senderFriendRequest, cancellationToken);
		}
		else if (!senderFriendRequest.Send(timeProvider))
		{
			return new ErrorResult("FriendRequest.AttemptsExceeded",
				$"Friend request can be sent at most {FriendRequest.MaxAttempts} times.");
		}

		try
		{
			await dbContext.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException exception) when (exception.IsUniqueViolation())
		{
			dbContext.ChangeTracker.Clear();
			senderFriendRequest = await dbContext.FriendRequests
				.AsNoTracking()
				.SingleAsync(friendRequest => friendRequest.SenderId == senderId && friendRequest.ReceiverId == receiverId, cancellationToken);
		}

		return Results.Ok(OutgoingFriendRequestReadModel.Sent(senderFriendRequest, receiverProfile, avatarUrls));
	}
}
