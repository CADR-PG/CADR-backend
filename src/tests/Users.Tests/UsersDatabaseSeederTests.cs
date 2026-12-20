using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Users.Database;
using Users.Database.Seeding;
using Users.Services;

namespace Users.Tests;

public sealed class UsersDatabaseSeederTests
{
	[Fact]
	public async Task SeedAsyncCreatesDefaultAccountsAndPreservesExistingUsersOnRestart()
	{
		await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
		await postgres.StartAsync();
		var options = new DbContextOptionsBuilder<UsersDbContext>().UseNpgsql(postgres.GetConnectionString()).Options;
		await using var dbContext = new UsersDbContext(options);
		await dbContext.Database.MigrateAsync();
		var seeder = new UsersDatabaseSeeder(dbContext);

		await seeder.SeedAsync();
		dbContext.ChangeTracker.Clear();
		var users = await dbContext.Users.OrderBy(user => user.Email).ToListAsync();
		Assert.Equal(["alice@example.com", "bob@example.com"], users.Select(user => user.Email));
		Assert.All(users, user => Assert.True(HashingService.IsValid(UsersDatabaseSeeder.Password, user.HashedPassword)));
		Assert.True(users[0].EmailConfirmation.IsConfirmed);
		Assert.False(users[1].EmailConfirmation.IsConfirmed);
		Assert.NotNull(users[1].EmailConfirmation.Code);
		await AssertActivityAsync();

		var alice = users[0];
		alice.Email = "changed@example.com";
		dbContext.Users.Remove(users[1]);
		await dbContext.SaveChangesAsync();
		dbContext.ChangeTracker.Clear();

		await seeder.SeedAsync();
		var reloaded = await dbContext.Users.AsNoTracking().ToDictionaryAsync(user => user.Id);
		Assert.Equal(2, reloaded.Count);
		Assert.Equal(alice.Email, reloaded[alice.Id].Email);
		Assert.Equal(alice.HashedPassword, reloaded[alice.Id].HashedPassword);
		Assert.Equal("bob@example.com", reloaded[users[1].Id].Email);
		await AssertActivityAsync();

		async Task AssertActivityAsync()
		{
			var ids = users.Select(user => user.Id).ToArray();
			Assert.Equal(ids, await dbContext.RefreshTokens.OrderBy(token => token.UserId).Select(token => token.UserId).ToArrayAsync());
			Assert.Equal(ids, await dbContext.UserLocationLogs.OrderBy(log => log.UserId).Select(log => log.UserId).ToArrayAsync());
			Assert.Equal(ids, await dbContext.UserSafeAccessPoints.OrderBy(point => point.UserId).Select(point => point.UserId).ToArrayAsync());
		}
	}
}
