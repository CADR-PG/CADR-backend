using Azure.Storage.Blobs;
using Community.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Stripe.Database;
using Shared.Extensions;
using Shared.Modules;
using Shop.Database;
using Users.Contracts;
using Users.Database;
using Wolverine;
using Wolverine.AzureServiceBus;
using Wolverine.Runtime;

namespace LocalSetup.Tests;

public sealed class ModuleRegistrationTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void OnlyBrokerConsumesSharedEndpoints(bool isBroker)
	{
		var builder = CreateBuilder();
		builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "api-settings.json"));
		builder.UseWolverine(options => options.UseAzureServiceBus(
			"Endpoint=sb://cadr-tests.servicebus.windows.net/;SharedAccessKeyName=tests;SharedAccessKey=dGVzdHM=").AutoProvision());
		var context = ModuleRegistration.CreateContext(builder);
		if (isBroker)
			builder.RegisterMessageBrokerModules(context);
		else
		{
			builder.AddBlobStorage();
			builder.RegisterApiModules(context);
		}

		using var host = builder.Build();
		var options = host.Services.GetRequiredService<IWolverineRuntime>().Options;
		var endpoints = options.Transports.AllEndpoints().ToDictionary(endpoint => endpoint.Uri.ToString());
		Assert.Equal(isBroker, endpoints["asb://queue/payments.commands"].IsListener);
		Assert.Equal(isBroker, endpoints["asb://topic/users.user-registered/community"].IsListener);
		Assert.Equal(isBroker, endpoints["asb://topic/users.user-registered/payments-stripe"].IsListener);
		Assert.Equal(isBroker, endpoints["asb://topic/users.user-registered/shop"].IsListener);
		Assert.Equal(isBroker, endpoints["asb://topic/payments.payment-status-changed/shop"].IsListener);

		if (isBroker)
		{
			Assert.Empty(host.Services.GetServices<BlobServiceClient>());
			return;
		}

		Assert.Single(host.Services.GetServices<BlobServiceClient>());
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
