using Azure.Storage.Blobs;
using Community.Database;
using Community.Services;
using LocalSetup.Data;
using LocalSetup.Seeders;
using Projects.Database;
using Shared.Services;
using Shop.Database;
using Shop.Services;
using Users.Database;

namespace LocalSetup;

internal sealed class LocalSetupRunner(
	UsersDbContext users,
	CommunityDbContext community,
	ProjectsDbContext projects,
	ShopDbContext shop,
	UserProfilesSynchronizer profiles,
	ShopUsersSynchronizer shopUsers,
	BlobServiceClient storage,
	ISnowflakeIdProvider ids,
	TimeProvider clock)
{
	private static readonly DatabaseSeedData Data = new();

	public async Task RunAsync(CancellationToken cancellationToken)
	{
		var accounts = Data.Accounts;
		Console.WriteLine($"Seeding {accounts.Users.Count} accounts with profiles and wallets");
		await UsersDatabaseSeeder.SeedAsync(users, accounts, cancellationToken);

		// Setup bypasses UserRegistered, so synchronize profiles and wallets explicitly.
		await profiles.SynchronizeAll(cancellationToken);
		await shopUsers.SynchronizeAll(cancellationToken);

		await CommunitySeeder.SeedAsync(community, storage, ids, clock, Data.Community, cancellationToken);

		foreach (var project in Data.Projects)
		{
			Console.WriteLine($"Seeding project: {project.Name}");
			await ProjectsSeeder.SeedAsync(projects, storage, project, cancellationToken);
		}

		foreach (var game in Data.Games)
		{
			Console.WriteLine($"Seeding game: {game.Title}");
			await ShopSeeder.SeedAsync(shop, storage, game, cancellationToken);
		}
	}
}
