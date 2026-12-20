using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;

namespace Shop.Core.Features;

internal readonly record struct GetUsersGamesLibrary(
	CurrentUser CurrentUser,
	[FromServices] ShopDbContext DbContext);

internal sealed class GetUsersGamesLibraryEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "my-library";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<OffsetPaginated<Game>>(200)
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetUsersGamesLibrary request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;
		var usersLibraryQuery = request.DbContext.LibraryEntries
			.Where(entry => entry.UserId == userId)
			.Select(entry => entry.Game);

		var paginatedListOfGames = await OffsetPaginated.Create(usersLibraryQuery, cancellationToken: cancellationToken);
		return Results.Ok(paginatedListOfGames);
	}
}