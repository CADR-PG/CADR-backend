using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.Friendships;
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

namespace Community.Core.Features.UserBlocks;

internal readonly record struct GetBlockedUsers(
	CurrentUser CurrentUser,
	[FromQuery] UserId? BlockedId,
	[FromQuery] string? SearchPhrase,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls,
	[FromQuery] int? PageNumber = 1,
	[FromQuery] int? PageSize = 50
);

internal sealed class GetBlockedUsersEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.UserBlocks;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<OffsetPaginated<BlockedUserReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetBlockedUsers request, CancellationToken cancellationToken)
	{
		var (currentUser, blockedId, searchPhrase, dbContext, avatarUrls, pageNumber, pageSize) = request;

		var baseDbQuery = dbContext.UserBlocks
			.AsNoTracking()
			.Where(userBlock => userBlock.BlockerId == currentUser.Id);

		if (blockedId is not null)
		{
			baseDbQuery = baseDbQuery.Where(userBlock => userBlock.BlockedId == blockedId);
		}

		if (!string.IsNullOrWhiteSpace(searchPhrase))
		{
			var pattern = LikePattern.Contains(searchPhrase);
			baseDbQuery = baseDbQuery.Where(userBlock => EF.Functions.ILike(userBlock.BlockedProfile!.Name, pattern, LikePattern.EscapeCharacter));
		}

		var finalDbQuery = baseDbQuery
			.OrderByDescending(userBlock => userBlock.BlockedAt)
			.Select(BlockedUserReadModel.GetMappingExpression(avatarUrls));

		var readModels = await OffsetPaginated.Create(finalDbQuery, pageNumber, pageSize, cancellationToken);
		return Results.Ok(readModels);
	}
}
