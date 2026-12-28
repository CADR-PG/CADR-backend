using Microsoft.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
// using Shop.Entities;
using Shared.ValueObjects;
using Shop.Entities.Catalog;
using Shop.Entities.Funds;
using Shop.Entities.Library;
using Shop.Entities.Payments;
using Shop.Entities.Shopping.Order;
using Shop.Entities.Users;
using Users.Contracts.Database.Configurations;

namespace Shop.Database;

public sealed class ShopDbContext(DbContextOptions<ShopDbContext> dbContextOptions) : DbContext(dbContextOptions)
{
	public DbSet<Game> Games { get; init; } = null!;
	public DbSet<Genre> Genres { get; init; } = null!;

	public DbSet<Price> Prices { get; init; } = null!;
	public DbSet<LibraryEntry> LibraryEntries { get; init; } = null!;
	public DbSet<GameVersion> GameVersions { get; init; } = null!;
	public DbSet<Order> Orders { get; init; } = null!;
	public DbSet<ShopUser> ShopUsers { get; init; } = null!;
	public DbSet<Wallets> Wallets { get; init; } = null!;
	public DbSet<Transactions> WalletTransactions { get; init; } = null!;
	public DbSet<GamePlays> GamePlays { get; init; } = null!;

	protected override void OnModelCreating(ModelBuilder builder)
	{
		builder.HasDefaultSchema(ShopModule.Name);
		builder.ApplyConfigurationsFromAssembly(typeof(ShopDbContext).Assembly);
		builder.ApplyConfiguration(new UserReferenceConfiguration());
		base.OnModelCreating(builder);
	}

	protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
	{
		configurationBuilder
			.Properties<UserId>()
			.HaveConversion<UserIdConverter>();
	}
}