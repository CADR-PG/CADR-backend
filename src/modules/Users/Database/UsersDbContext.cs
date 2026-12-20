using Microsoft.EntityFrameworkCore;
using Shared.Modules;
using Shared.ValueObjects;
using Users.Database.Configurations;
using Users.Entities;

namespace Users.Database;

internal sealed class UsersDbContext
	(DbContextOptions<UsersDbContext> dbContextOptions) : DbContext(dbContextOptions)
{
	public DbSet<User> Users { get; init; } = null!;
	public DbSet<RefreshToken> RefreshTokens { get; init; } = null!;
	public DbSet<UserLocationLog> UserLocationLogs { get; init; } = null!;
	public DbSet<UserSafeAccessPoint> UserSafeAccessPoints { get; init; } = null!;

	protected override void OnModelCreating(ModelBuilder builder)
	{
		builder.HasDefaultSchema(UsersModule.Name);
		// Contracts also contain a mapping for other modules' read-only reference to Users.
		builder.ApplyConfigurationsFromAssembly(typeof(UsersDbContext).Assembly,
			type => type.Namespace == typeof(UserConfiguration).Namespace);
		base.OnModelCreating(builder);
	}

	protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
	{
		configurationBuilder
			.Properties<UserId>()
			.HaveConversion<UserIdConverter>();
	}
}