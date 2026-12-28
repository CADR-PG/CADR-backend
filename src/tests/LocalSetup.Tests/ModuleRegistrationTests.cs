using Community.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Stripe.Database;
using Shop.Database;
using Users.Contracts;
using Users.Database;
using Wolverine;
using Wolverine.AzureServiceBus;

namespace LocalSetup.Tests;

public sealed class ModuleRegistrationTests
{
	[Fact]
	public async Task ApiDeclaresBrokerResourcesWithoutConsumingMessages()
	{
		await using var options = new WolverineOptions();
		options.UseAzureServiceBus("Endpoint=sb://cadr-tests.servicebus.windows.net/;SharedAccessKeyName=tests;SharedAccessKey=dGVzdHM=")
			.AutoProvision();
		foreach (var module in ModuleRegistration.CreateContext(CreateBuilder()).Modules)
			module.ConfigureApiMessaging(options);

		var endpoints = options.Transports.AllEndpoints().ToDictionary(endpoint => endpoint.Uri.ToString());
		Assert.False(endpoints["asb://queue/payments.commands"].IsListener);
		Assert.False(endpoints["asb://topic/users.user-registered/community"].IsListener);
		Assert.False(endpoints["asb://topic/users.user-registered/payments-stripe"].IsListener);
		Assert.False(endpoints["asb://topic/users.user-registered/shop"].IsListener);
		Assert.False(endpoints["asb://topic/payments.payment-status-changed/shop"].IsListener);

		var transport = options.Transports.GetOrCreate<AzureServiceBusTransport>();
		var subscription = transport.Topics["payments.payment-status-changed"].FindOrCreateSubscription("shop");
		Assert.True(subscription.Options.RequiresSession);
	}

	[Fact]
	public void InfrastructureRegistersScopedContextsInMigrationOrder()
	{
		var builder = CreateBuilder();
		ModuleRegistration.CreateContext(builder);

		using var host = builder.Build();
		using var scope = host.Services.CreateScope();
		var services = scope.ServiceProvider;
		var databases = services.GetServices<DbContext>();
		Assert.NotNull(services.GetRequiredService<IUsersProvider>());

		var stripe = services.GetRequiredService<PaymentsStripeDbContext>();
		Assert.Collection(databases,
			db => Assert.Same(services.GetRequiredService<UsersDbContext>(), db),
			db => Assert.Same(services.GetRequiredService<CommunityDbContext>(), db),
			db => Assert.Same(stripe, db),
			db => Assert.Equal("ProjectsDbContext", db.GetType().Name),
			db => Assert.Same(services.GetRequiredService<ShopDbContext>(), db));

		// Stripe has no local seeder. Its migration schema differs from its assembly name.
		var options = stripe.GetService<IDbContextOptions>().Extensions.OfType<RelationalOptionsExtension>().Single();
		Assert.Equal("Payments-Stripe", options.MigrationsHistoryTableSchema);
	}

	private static HostApplicationBuilder CreateBuilder()
	{
		var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
		builder.Configuration["PostgreSql:ConnectionString"] = "Host=localhost;Database=cadr";
		return builder;
	}
}
