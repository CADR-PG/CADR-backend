using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;

namespace Shop.Core.Features;

internal readonly record struct PublishVersion(
	[FromBody] PublishVersion.Data Body,
	CurrentUser CurrentUser,
	[FromRoute] Guid GameId,
	[FromServices] ShopDbContext DbContext)
{
	internal record Data(Guid GameVersionId);
};

internal sealed class PublishVersionEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "{GameId}/publish-version";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces(200)
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`GameVersionNotFound`");

	public static async Task<IResult> Handle([AsParameters] PublishVersion request, CancellationToken cancellationToken)
	{
		var gameId = request.GameId;
		var gameVersionId = request.Body.GameVersionId;

		var versionBelongsToGame = await request.DbContext.GameVersions
			.AnyAsync(v => v.Id == gameVersionId && v.GameId == gameId, cancellationToken);
		if (!versionBelongsToGame)
			return new ErrorResult("GameVersionNotFound", "Version does not belong to this game.", 404);

		var game = await request.DbContext.Games.FirstAsync(g => g.Id == gameId, cancellationToken);

		game.ActiveVersionId = gameVersionId;
		game.State = GameStates.Published;

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.Ok();
	}
}