using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Shop.Database;
using Shop.Entities.Catalog;
using Shop.Entities.Library;
using Shop.Entities.Shopping.Order;
using Shop.Services;

namespace LocalSetup.Seeders;

internal sealed record GameLocalData(
	Guid Id, Guid VersionId, Guid ProjectId, Guid SceneId, UserId Author, string Title,
	string Description, string Genre, UserId? Reader, IReadOnlyList<AssetLocalData> Assets);

internal static class ShopSeeder
{
	public static async Task SeedAsync(ShopDbContext db, BlobServiceClient storage, GameLocalData data,
		CancellationToken cancellationToken)
	{
		var now = DateTime.UtcNow;
		await SeedGameAsync(db, data, now, cancellationToken);
		await SeedPublishedVersionAsync(db, storage, data, now, cancellationToken);
		if (data.Reader is { } reader)
		{
			await SeedLibraryEntryAsync(db, reader, data.Id, now, cancellationToken);
		}

		await db.SaveChangesAsync(cancellationToken);
	}

	private static async Task SeedGameAsync(ShopDbContext db, GameLocalData data, DateTime now,
		CancellationToken cancellationToken)
	{
		if (await db.Games.AnyAsync(game => game.Id == data.Id, cancellationToken))
		{
			return;
		}

		var game = new Game
		{
			Id = data.Id,
			Title = data.Title,
			AuthorId = data.Author,
			Description = data.Description,
			CreatedAt = now,
			State = GameStates.Published,
			ActiveVersionId = data.VersionId
		};
		game.SetPrice(WalletCurrencies.Default, 0);
		var genre = await db.Genres.FirstOrDefaultAsync(g => g.Name == data.Genre, cancellationToken);
		game.Genres.Add(genre ?? new Genre { Id = Guid.NewGuid(), Name = data.Genre });
		db.Games.Add(game);
	}

	private static async Task SeedPublishedVersionAsync(ShopDbContext db, BlobServiceClient storage,
		GameLocalData data, DateTime now, CancellationToken cancellationToken)
	{
		var version = await db.GameVersions.FindAsync([data.VersionId], cancellationToken);
		if (version is null)
		{
			version = new GameVersion
			{
				Id = data.VersionId,
				GameId = data.Id,
				ProjectId = data.ProjectId,
				Version = "1.0.0",
				MainSceneFileId = data.SceneId,
				CreatedAt = now
			};
			db.GameVersions.Add(version);
		}

		// Restore the published files from the original fixtures, not a developer's edited project.
		foreach (var asset in data.Assets)
		{
			var blobName = $"{version.BlobResourceName}/{version.ProjectId}/{asset.Id}";
			await BlobStorageSeeder.EnsureAsync(storage, GameVersion.BlobContainerName, blobName, asset, cancellationToken);
		}
	}

	private static async Task SeedLibraryEntryAsync(ShopDbContext db, UserId reader, Guid gameId, DateTime now,
		CancellationToken cancellationToken)
	{
		if (await db.LibraryEntries.AnyAsync(e => e.UserId == reader && e.GameId == gameId, cancellationToken))
		{
			return;
		}

		var order = Order.Create(reader, gameId, 0, WalletCurrencies.Default, OrderStatus.Succeeded);
		db.Orders.Add(order);
		if (!await db.GamePlays.AnyAsync(p => p.GameId == gameId && p.UserId == reader, cancellationToken))
		{
			db.GamePlays.Add(GamePlays.Create(gameId, reader, now, now));
		}

		db.LibraryEntries.Add(new LibraryEntry
		{
			Id = Guid.NewGuid(),
			UserId = reader,
			GameId = gameId,
			OrderId = order.Id,
			AcquiredAt = now
		});
	}
}
