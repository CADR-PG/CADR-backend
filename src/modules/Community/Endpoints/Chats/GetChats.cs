using Community.Avatars;
using Community.Database;
using Community.Database.Extensions;
using Community.Models.Chats;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;

namespace Community.Endpoints.Chats;

internal readonly record struct GetPaginatedChats(
	CurrentUser CurrentUser,
	[FromQuery] string? SearchPhrase,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls,
	[FromQuery] int? PageNumber = 1,
	[FromQuery] int? PageSize = 50
);

internal sealed class GetPaginatedChatsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Chats;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<OffsetPaginated<ChatReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetPaginatedChats request, CancellationToken cancellationToken)
	{
		var (currentUser, searchPhrase, dbContext, avatarUrls, pageNumber, pageSize) = request;

		var finalDbQuery = dbContext.Chats
			.AsNoTracking()
			.AccessibleBy(currentUser.Id)
			.FilterBy(searchPhrase, currentUser.Id)
			.OrderByLastActivity()
			.Select(ChatReadModel.GetMappingExpression(currentUser.Id, dbContext, avatarUrls));

		var readModels = await OffsetPaginated.Create(finalDbQuery, pageNumber, pageSize, cancellationToken);
		return Results.Ok(readModels);
	}
}
