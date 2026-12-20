using Community.Avatars;
using Community.Database;
using Community.Database.Extensions;
using Community.Models.Friendships;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Shared.ValueObjects;

namespace Community.Endpoints.FriendRequests;

internal readonly record struct GetIncomingFriendRequests(
	CurrentUser CurrentUser,
	[FromQuery] UserId? SenderId,
	[FromQuery] string? SearchPhrase,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls,
	[FromQuery] int? PageNumber = 1,
	[FromQuery] int? PageSize = 50
);

internal sealed class GetIncomingFriendRequestsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.FriendRequests;
	public static string Route => "incoming";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<OffsetPaginated<IncomingFriendRequestReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetIncomingFriendRequests request, CancellationToken cancellationToken)
	{
		var (currentUser, senderId, searchPhrase, dbContext, avatarUrls, pageNumber, pageSize) = request;

		var baseDbQuery = dbContext.FriendRequests
			.AsNoTracking()
			.Incoming(currentUser.Id)
			.Pending();

		if (senderId is { } userId)
			baseDbQuery = baseDbQuery.Outgoing(userId);

		var finalDbQuery = baseDbQuery
			.SearchSender(searchPhrase)
			.OrderByDescending(friendRequest => friendRequest.SentAt)
			.Select(IncomingFriendRequestReadModel.GetMappingExpression(avatarUrls));

		var readModels = await OffsetPaginated.Create(finalDbQuery, pageNumber, pageSize, cancellationToken);
		return Results.Ok(readModels);
	}
}
