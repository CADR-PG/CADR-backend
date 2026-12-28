using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Users.Database;
using Users.Entities;
using Users.Services;
using Users.ValueObjects;

namespace LocalSetup.Seeders;

internal sealed record AccountLocalData(
	UserId Id, string Email, bool Confirmed, string City, string Ip, double Latitude, double Longitude);

internal sealed record UsersLocalData(string Password, IReadOnlyList<AccountLocalData> Users);

internal static class UsersDatabaseSeeder
{
	public static async Task SeedAsync(UsersDbContext dbContext, UsersLocalData accounts,
		CancellationToken cancellationToken = default)
	{
		var ids = accounts.Users.Select(account => account.Id).ToArray();
		var emails = accounts.Users.Select(account => account.Email).ToArray();
		var existingUsers = await dbContext.Users
			.Where(user => ids.Contains(user.Id) || emails.Contains(user.Email))
			.Select(user => new { user.Id, user.Email })
			.ToListAsync(cancellationToken);

		var loginAt = DateTime.UtcNow.AddDays(-2);
		foreach (var account in accounts.Users)
		{
			// Identify accounts by ID so a developer's email change survives a rerun.
			if (!existingUsers.Any(user => user.Id == account.Id))
			{
				if (existingUsers.Any(user => user.Email == account.Email))
				{
					throw new InvalidOperationException(
						$"Local account email {account.Email} belongs to another user. Resolve the conflict before seeding.");
				}

				dbContext.Users.Add(CreateUser(account, accounts.Password, loginAt));
			}

			await SeedActivityAsync(dbContext, account, loginAt, cancellationToken);
		}

		await dbContext.SaveChangesAsync(cancellationToken);
	}

	private static User CreateUser(AccountLocalData account, string password, DateTime loginAt)
	{
		var user = new User
		{
			Id = account.Id,
			Email = account.Email,
			HashedPassword = HashingService.Hash(password),
			LastLoggedInAt = loginAt
		};

		if (account.Confirmed)
		{
			user.EmailConfirmation.IsConfirmed = true;
		}
		else
		{
			user.SetupEmailConfirmation(account.Email);
		}

		return user;
	}

	private static async Task SeedActivityAsync(UsersDbContext dbContext, AccountLocalData account,
		DateTime loginAt, CancellationToken cancellationToken)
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