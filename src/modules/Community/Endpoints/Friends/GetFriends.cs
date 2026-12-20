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

namespace Community.Endpoints.Friends;

internal readonly record struct GetFriends(
	CurrentUser CurrentUser,
	[FromQuery] UserId? FriendId,
	[FromQuery] string? SearchPhrase,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls,
	[FromQuery] int? PageNumber = 1,
	[FromQuery] int? PageSize = 50
);

internal sealed class GetFriendsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Friends;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<OffsetPaginated<FriendReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetFriends request, CancellationToken cancellationToken)
	{
		var (currentUser, friendId, searchPhrase, dbContext, avatarUrls, pageNumber, pageSize) = request;

		var baseDbQuery = dbContext.Friendships
			.AsNoTracking()
			.ForUser(currentUser.Id);

		if (friendId is { } userId)
			baseDbQuery = baseDbQuery.ForUser(userId);

		var finalDbQuery = baseDbQuery
			.Search(searchPhrase, currentUser.Id)
			.OrderByDescending(friendship => friendship.StartedAt)
			.Select(FriendReadModel.GetMappingExpression(currentUser.Id, avatarUrls));

		var readModels = await OffsetPaginated.Create(finalDbQuery, pageNumber, pageSize, cancellationToken);
		return Results.Ok(readModels);
	}
}
