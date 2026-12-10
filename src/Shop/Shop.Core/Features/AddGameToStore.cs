using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Payments.Contracts.Commands;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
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
	// Amounts in minor units. Amount is the base PLN price; AmountEur / AmountUsd are optional prices set by the author.
	internal record Data(string Title, string Description, string Version, long Amount, int AgeRestriction, GameStates State, Guid MainSceneFileId,
		long? AmountEur = null, long? AmountUsd = null);
};

internal sealed class AddGameToStoreEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<AddGameToStore, AddGameToStoreHandler>("{ProjectId}/add-game-to-store")
		.Produces<GameReadModel>(201)
		.AddValidation<AddGameToStore.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");
}

internal sealed class AddGameToStoreHandler(
	IDbContextOutbox<ShopDbContext> outbox,
	GameSnapshotService snapshotService
	) : IHttpRequestHandler<AddGameToStore>
{
	public async Task<IResult> Handle(AddGameToStore request, CancellationToken cancellationToken)
	{
		var (title, description, version, amount, ageRestriction, state, mainSceneFileId, amountEur, amountUsd) = request.Body;
		var projectId = request.ProjectId;
		var user = request.CurrentUser;

		var otherPrices = new Dictionary<string, long>();
		if (amountEur is { } eur) otherPrices[WalletCurrencies.Eur] = eur;
		if (amountUsd is { } usd) otherPrices[WalletCurrencies.Usd] = usd;

		var game = Game.Create(title, description, amount, WalletCurrencies.Default, ageRestriction, state, user.Id, otherPrices);
		var basePrice = game.FindPrice(WalletCurrencies.Default)!; // always set - Amount is the PLN price
		await outbox.DbContext.Games.AddAsync(game, cancellationToken);

		var gameVersion = await snapshotService.CreateSnapshot(game.Id, projectId, version, mainSceneFileId, cancellationToken);
		game.ActiveVersionId = gameVersion.Id;

		await outbox.PublishAsync(new CreateProduct(
			game.Id.ToString(),
			game.Title,
			game.Description,
			basePrice.Amount,
			basePrice.Currency,
			Metadata: new Dictionary<string, string>
			{
				[PaymentMetadata.GameId] = game.Id.ToString(),
				[PaymentMetadata.VersionId] = gameVersion.Id.ToString(),
			}));
		await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);

		return Results.Ok(GameReadModel.From(game, WalletCurrencies.Default));
	}
}

internal sealed class AddGameToStoreValidator : AbstractValidator<AddGameToStore.Data>
{
	public AddGameToStoreValidator()
	{
		RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
		RuleFor(x => x.AmountEur).GreaterThanOrEqualTo(0);
		RuleFor(x => x.AmountUsd).GreaterThanOrEqualTo(0);
	}
}