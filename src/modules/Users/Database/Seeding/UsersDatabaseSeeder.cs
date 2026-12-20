using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Users.Entities;
using Users.Services;
using Users.ValueObjects;

namespace Users.Database.Seeding;

internal sealed class UsersDatabaseSeeder(UsersDbContext dbContext)
{
	internal const string Password = "TestPassword123!";

	private sealed record Account(UserId Id, string Email, bool Confirmed, string City, string Ip, double Latitude, double Longitude);

	private static readonly Account[] Accounts =
	[
		new(new UserId(Guid.Parse("00000000-0000-0000-0000-000000000001")), "alice@example.com", true, "Gdańsk", "192.0.2.1", 54.352, 18.6466),
		new(new UserId(Guid.Parse("00000000-0000-0000-0000-000000000002")), "bob@example.com", false, "Warszawa", "192.0.2.2", 52.2297, 21.0122)
	];

	public async Task SeedAsync(CancellationToken cancellationToken = default)
	{
		var ids = Accounts.Select(account => account.Id).ToArray();
		var emails = Accounts.Select(account => account.Email).ToArray();
		var existing = await dbContext.Users
			.Where(user => ids.Contains(user.Id) || emails.Contains(user.Email))
			.Select(user => new { user.Id, user.Email })
			.ToListAsync(cancellationToken);

		var loginAt = DateTime.UtcNow.AddDays(-2);
		foreach (var account in Accounts)
		{
			if (existing.All(user => user.Id != account.Id))
			{
				if (existing.Any(user => user.Email == account.Email))
					continue;

				var user = new User
				{
					Id = account.Id,
					Email = account.Email,
					HashedPassword = HashingService.Hash(Password),
					LastLoggedInAt = loginAt
				};

				if (account.Confirmed)
					user.EmailConfirmation.IsConfirmed = true;
				else
					user.SetupEmailConfirmation(account.Email);

				dbContext.Users.Add(user);
			}

			await SeedActivityAsync(account, loginAt, cancellationToken);
		}

		await dbContext.SaveChangesAsync(cancellationToken);
	}

	private async Task SeedActivityAsync(Account account, DateTime loginAt, CancellationToken cancellationToken)
	{
		// Each table uses the account GUID as its stable seed key, independent of real user activity.
		var id = account.Id.Value;
		var tokenId = new TokenId(id);
		if (!await dbContext.RefreshTokens.AnyAsync(token => token.Id == tokenId, cancellationToken))
		{
			dbContext.RefreshTokens.Add(new RefreshToken
			{
				Id = tokenId,
				UserId = account.Id,
				CreatedAt = loginAt,
				ExpiresAt = loginAt.AddDays(1)
			});
		}

		if (!await dbContext.UserLocationLogs.AnyAsync(log => log.Id == id, cancellationToken))
		{
			dbContext.UserLocationLogs.Add(new UserLocationLog
			{
				Id = id,
				UserId = account.Id,
				AuthenticationType = AuthenticationType.Login,
				OccuredAt = loginAt,
				IpAddress = account.Ip,
				Latitude = account.Latitude,
				Longitude = account.Longitude,
				Country = "Poland",
				City = account.City
			});
		}

		if (!await dbContext.UserSafeAccessPoints.AnyAsync(point => point.Id == id, cancellationToken))
		{
			dbContext.UserSafeAccessPoints.Add(new UserSafeAccessPoint
			{
				Id = id,
				UserId = account.Id,
				Name = account.City,
				CreatedAt = loginAt,
				EditedAt = null,
				Latitude = account.Latitude,
				Longitude = account.Longitude,
				Radius = 1
			});
		}
	}
}
