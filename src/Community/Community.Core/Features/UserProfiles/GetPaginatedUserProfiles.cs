using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Profiles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;

namespace Community.Core.Features.UserProfiles;

internal readonly record struct GetPaginatedUserProfiles(
	CurrentUser CurrentUser,
	[FromQuery] string? SearchPhrase,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls,
	[FromQuery] int? PageNumber = 1,
	[FromQuery] int? PageSize = 50
);

internal sealed class GetPaginatedUserProfilesEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.UserProfiles;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<OffsetPaginated<UserProfileSummaryReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetPaginatedUserProfiles request, CancellationToken cancellationToken)
	{
		var (currentUser, searchPhrase, dbContext, avatarUrls, pageNumber, pageSize) = request;

		var baseDbQuery = dbContext.UserProfiles
			.AsNoTracking()
			.Where(userProfile => userProfile.UserId != currentUser.Id)
			.Where(userProfile => !dbContext.UserBlocks.Any(userBlock =>
				(userBlock.BlockerId == currentUser.Id && userBlock.BlockedId == userProfile.UserId) ||
				(userBlock.BlockerId == userProfile.UserId && userBlock.BlockedId == currentUser.Id)));

		if (!string.IsNullOrWhiteSpace(searchPhrase))
		{
			var pattern = LikePattern.Contains(searchPhrase);
			baseDbQuery = baseDbQuery.Where(userProfile => EF.Functions.ILike(userProfile.Name, pattern, LikePattern.EscapeCharacter));
		}

		var finalDbQuery = baseDbQuery
			.OrderBy(userProfile => userProfile.Name)
			.ThenBy(userProfile => userProfile.UserId)
			.Select(UserProfileSummaryReadModel.GetMappingExpression(avatarUrls));

		var readModels = await OffsetPaginated.Create(finalDbQuery, pageNumber, pageSize, cancellationToken);
		return Results.Ok(readModels);
	}
}
