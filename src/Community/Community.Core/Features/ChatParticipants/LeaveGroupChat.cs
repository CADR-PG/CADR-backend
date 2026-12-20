using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.Chats;
using Community.Core.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Core.Features.ChatParticipants;

internal readonly record struct LeaveGroupChat(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider
);

internal sealed class LeaveGroupChatEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.GroupChatParticipants;
	public static string Route => "{chatId:long}/leave";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`GroupChat.NotFound`");

	public static async Task<IResult> Handle([AsParameters] LeaveGroupChat request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, dbContext, timeProvider) = request;

		await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
		await dbContext.LockChatForUpdate(chatId, cancellationToken);

		var currentMember = await dbContext.ChatParticipants
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.Where(participant => participant.Chat!.Type == ChatType.Group)
			.Include(participant => participant.Chat)
			.FirstOrDefaultAsync(cancellationToken);

		if (currentMember is null)
			return new ErrorResult("GroupChat.NotFound", "Group chat does not exist.", 404);

		if (currentMember.Role == ChatParticipantRole.Admin)
		{
			var otherActiveMembers = dbContext.ChatParticipants
				.Active(chatId)
				.Where(participant => participant.UserId != currentUser.Id);

			var hasOtherAdmin = await otherActiveMembers
				.AnyAsync(participant => participant.Role == ChatParticipantRole.Admin, cancellationToken);

			if (!hasOtherAdmin)
			{
				var successor = await otherActiveMembers
					.OrderBy(participant => participant.JoinedAt)
					.ThenBy(participant => participant.UserId)
					.FirstOrDefaultAsync(cancellationToken);

				if (successor is null)
					currentMember.Chat!.MarkAsDeleted(currentUser.Id, timeProvider);
				else
					successor.PromoteToAdmin();
			}
		}

		currentMember.Deactivate(timeProvider);

		await dbContext.SaveChangesAsync(cancellationToken);
		await transaction.CommitAsync(cancellationToken);

		return Results.NoContent();
	}
}
