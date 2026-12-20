using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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

internal readonly record struct AddGameToStore(
	[FromBody] AddGameToStore.Data Body,
	CurrentUser CurrentUser,
	[FromRoute] Guid ProjectId,
	[FromServices] IDbContextOutbox<ShopDbContext> Outbox,
	[FromServices] GameSnapshotService SnapshotService)
{
	internal record Data(string Title, string Description, string Version, long Amount, int AgeRestriction, GameStates State, Guid MainSceneFileId,
		long? AmountEur = null, long? AmountUsd = null);
};

internal sealed class AddGameToStoreEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "{ProjectId}/add-game-to-store";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<GameReadModel>(201)
		.AddValidation<AddGameToStore.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] AddGameToStore request, CancellationToken cancellationToken)
	{
		var (title, description, version, amount, ageRestriction, state, mainSceneFileId, amountEur, amountUsd) = request.Body;
		var projectId = request.ProjectId;
		var user = request.CurrentUser;

		var otherPrices = new Dictionary<string, long>();
		if (amountEur is { } eur) otherPrices[WalletCurrencies.Eur] = eur;
		if (amountUsd is { } usd) otherPrices[WalletCurrencies.Usd] = usd;

		var game = Game.Create(title, description, amount, WalletCurrencies.Default, ageRestriction, state, user.Id, otherPrices);
		var basePrice = game.FindPrice(WalletCurrencies.Default)!;
		await request.Outbox.DbContext.Games.AddAsync(game, cancellationToken);

		var gameVersion = await request.SnapshotService.CreateSnapshot(game.Id, projectId, version, mainSceneFileId, cancellationToken);
		game.ActiveVersionId = gameVersion.Id;

		await request.Outbox.PublishAsync(new CreateProduct(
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
		await request.Outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);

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