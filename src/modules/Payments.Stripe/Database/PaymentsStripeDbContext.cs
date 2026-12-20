using Microsoft.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Payments.Stripe.Entities;
using Shared.ValueObjects;
using Users.Contracts.Database.Configurations;
using Users.Contracts.Database.References;

namespace Payments.Stripe.Database;

public sealed class PaymentsStripeDbContext(DbContextOptions<PaymentsStripeDbContext> dbContextOptions) : DbContext(dbContextOptions)
{
	public DbSet<UserReference> Users { get; init; } = null!;
	public DbSet<StripeCutomer> StripeCustomers { get; init; } = null!;

	protected override void OnModelCreating(ModelBuilder builder)
	{
		builder.HasDefaultSchema(PaymentsStripeModule.Name);
		builder.ApplyConfigurationsFromAssembly(typeof(PaymentsStripeDbContext).Assembly);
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