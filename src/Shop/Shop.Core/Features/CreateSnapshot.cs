using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.ReadModels;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal readonly record struct CreateSnapshot(
	[FromBody] CreateSnapshot.Data Body,
	CurrentUser CurrentUser,
	[FromRoute] Guid ProjectId,
	[FromServices] ShopDbContext DbContext,
	[FromServices] GameSnapshotService SnapshotService)
{
	internal record Data(Guid GameId, string Version, Guid MainSceneFileId);
};

internal sealed class CreateSnapshotEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "{ProjectId}/create-snapshot";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<Uri>(201)
		.Produces<GameVersionReadModel>(201)
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] CreateSnapshot request, CancellationToken cancellationToken)
	{
		var (gameId, version, mainSceneFileId) = request.Body;
		var projectId = request.ProjectId;

		var gameVersion = await request.SnapshotService.CreateSnapshot(gameId, projectId, version, mainSceneFileId, cancellationToken);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.Created($"shop/game-versions/{gameVersion.Id}", GameVersionReadModel.From(gameVersion));
	}
}