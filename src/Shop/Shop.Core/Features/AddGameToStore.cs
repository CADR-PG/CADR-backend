using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Payments.Contracts.Commands;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;
using Shop.Core.ReadModels;
using Shop.Core.Services;
using Wolverine.EntityFrameworkCore;

namespace Shop.Core.Features;

internal sealed record AddGameToStore(
	[FromBody] AddGameToStore.Data Body,
	CurrentUser CurrentUser,
	[FromRoute] Guid ProjectId) : IHttpRequest
{
	internal record Data(string Title, string Description, string Version, long Amount, int AgeRestriction, GameStates State, Guid MainSceneFileId);
};

internal sealed class AddGameToStoreEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<AddGameToStore, AddGameToStoreHandler>("{ProjectId}/add-game-to-store")
		.RequireAuthorization()
		.Produces<GameReadModel>(201)
		.ProducesError(401, "`UnauthorizedError`");
}

internal sealed class AddGameToStoreHandler(
	IDbContextOutbox<ShopDbContext> outbox,
	GameSnapshotService snapshotService
	) : IHttpRequestHandler<AddGameToStore>
{
	public async Task<IResult> Handle(AddGameToStore request, CancellationToken cancellationToken)
	{
		var (title, description, version, amount, ageRestriction, state, mainSceneFileId) = request.Body;
		var projectId = request.ProjectId;
		var user = request.CurrentUser;

		var game = Game.Create(title, description, amount, "PLN", ageRestriction, state, user.Id);
		await outbox.DbContext.Games.AddAsync(game, cancellationToken);

		var gameVersion = await snapshotService.CreateSnapshot(game.Id, projectId, version, mainSceneFileId, cancellationToken);
		game.ActiveVersionId = gameVersion.Id;

		await outbox.PublishAsync(new CreateProduct(
			game.Id.ToString(),
			game.Title,
			game.Description,
			game.Price.Amount,
			game.Price.Currency,
			Metadata: new Dictionary<string, string>
			{
				[PaymentMetadata.GameId] = game.Id.ToString(),
				[PaymentMetadata.VersionId] = gameVersion.Id.ToString(),
			}));
		await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);

		return Results.Ok(GameReadModel.From(game));
	}
}