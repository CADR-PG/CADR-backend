using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Friendships;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Shared.ValueObjects;

namespace Community.Core.Features.Friends;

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
			.Where(friendship => friendship.LowerUserId == currentUser.Id || friendship.HigherUserId == currentUser.Id);

		if (friendId is not null)
		{
			baseDbQuery = baseDbQuery.Where(friendship =>
				friendship.LowerUserId == friendId || friendship.HigherUserId == friendId);
		}

		if (!string.IsNullOrWhiteSpace(searchPhrase))
		{
			var pattern = LikePattern.Contains(searchPhrase);
			baseDbQuery = baseDbQuery.Where(friendship => friendship.LowerUserId == currentUser.Id
				? EF.Functions.ILike(friendship.HigherUser!.Name, pattern, LikePattern.EscapeCharacter)
				: EF.Functions.ILike(friendship.LowerUser!.Name, pattern, LikePattern.EscapeCharacter)
			);
		}

		var finalDbQuery = baseDbQuery
			.OrderByDescending(friendship => friendship.StartedAt)
			.Select(FriendReadModel.GetMappingExpression(currentUser.Id, avatarUrls));

		var readModels = await OffsetPaginated.Create(finalDbQuery, pageNumber, pageSize, cancellationToken);
		return Results.Ok(readModels);
	}
}
