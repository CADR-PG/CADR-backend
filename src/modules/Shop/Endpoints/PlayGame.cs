using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Extensions;
using Shop.Database;
using Shop.Entities.Catalog;
using Shop.ReadModels;

namespace Shop.Endpoints;

internal readonly record struct PlayGame(
	CurrentUser CurrentUser,
	[FromRoute] Guid GameId,
	[FromServices] ShopDbContext DbContext,
	[FromServices] BlobServiceClient BlobServiceClient,
	[FromServices] ILogger<PlayGameEndpoint> Logger);

internal sealed class PlayGameEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "{GameId}/play-game";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<PlayGameReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`GameVersionNotFound`")
		.ProducesError(403, "ForbiddenError");

	public static async Task<IResult> Handle([AsParameters] PlayGame request, CancellationToken cancellationToken)
	{
		var gameId = request.GameId;
		var userId = request.CurrentUser.Id;

		var isGameInUsersLibrary = await request.DbContext.LibraryEntries.AnyAsync(x => x.UserId == userId && x.GameId == gameId, cancellationToken);

		if (!isGameInUsersLibrary)
			return Results.Unauthorized();

		var version = await request.DbContext.Games
			.Where(g => g.Id == gameId && g.ActiveVersionId != null)
			.Join(request.DbContext.GameVersions, g => g.ActiveVersionId, v => v.Id, (g, v) => v)
			.FirstOrDefaultAsync(cancellationToken);

		if (version is null)
			return new ErrorResult("GameVersionNotFound", "Game has no published version.", 404);

		await RegisterPlay(request, cancellationToken);

		var container = request.BlobServiceClient.GetBlobContainerClient(GameVersion.BlobContainerName);
		var prefix = $"{version.BlobResourceName}/{version.ProjectId}/";
		var expiresOn = DateTimeOffset.UtcNow.AddHours(2);

		var mainScenePath = version.MainSceneFileId?.ToString();

		var assets = new List<GameAssetsReadModel>();
		await foreach (var blob in container.GetBlobsAsync(new GetBlobsOptions { Prefix = prefix }, cancellationToken: cancellationToken))
		{
			var blobClient = container.GetBlobClient(blob.Name);
			var url = blobClient.GenerateSasUri(BlobSasPermissions.Read, expiresOn).ForBrowser();
			var asset = new GameAssetsReadModel { Path = blob.Name[prefix.Length..], Url = url };

			if (mainScenePath is not null && asset.Path == mainScenePath)
				assets.Insert(0, asset);
			else
				assets.Add(asset);
		}

		return Results.Ok(new PlayGameReadModel
		{
			GameId = gameId,
			VersionId = version.Id,
			ExpiresOn = expiresOn,
			Assets = assets
		});
	}

	private static async Task RegisterPlay(PlayGame request, CancellationToken cancellationToken)
	{
		var gameId = request.GameId;
		var userId = request.CurrentUser.Id;
		var now = DateTime.UtcNow;

		try
		{
			var updated = await request.DbContext.GamePlays
				.Where(i => i.GameId == gameId && i.UserId == userId)
				.ExecuteUpdateAsync(s => s.SetProperty(i => i.LastPlayedAt, now), cancellationToken);

			if (updated > 0)
				return;

			var play = GamePlays.Create(gameId, userId, now, now);
			request.DbContext.GamePlays.Add(play);

			try
			{
				await request.DbContext.SaveChangesAsync(cancellationToken);
			}
			catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
			{
				request.DbContext.Entry(play).State = EntityState.Detached;
			}
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			request.Logger.LogWarning(ex, "Failed to register play of game {GameId} for user {UserId}", gameId, userId);
		}
	}
}