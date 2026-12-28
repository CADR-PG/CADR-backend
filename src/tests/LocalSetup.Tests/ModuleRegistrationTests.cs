using Azure.Storage.Blobs;
using Community.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Stripe.Database;
using Shared.Exceptions;
using Shared.Extensions;
using Shared.Messaging;
using Shared.Modules;
using Shared.Services;
using Shop.Database;
using Users.Contracts;
using Users.Database;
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
		if (isBroker)
		{
			builder.Configuration["Payments:Stripe:SecretApiKey"] = "sk_test_example";
			builder.Configuration["Shared:Messaging:AzureServiceBusConnectionString"] =
				"Endpoint=sb://cadr-tests.servicebus.windows.net/;SharedAccessKeyName=tests;SharedAccessKey=dGVzdHM=";
			builder.AddBrokerMessaging();
		}
		else
		{
			builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "api-settings.json"));
			builder.Services.AddSnowflakeIdProvider(builder.Configuration);
			builder.AddBlobStorage();
			builder.AddApiMessaging();
		}

		var context = ModuleRegistration.CreateContext(builder);
		if (isBroker)
			builder.RegisterMessageBrokerModules(context);
		else
			builder.RegisterApiModules(context);

		using var host = builder.Build();
		var options = host.Services.GetRequiredService<IWolverineRuntime>().Options;
		Assert.Equal(isBroker ? "message-broker" : "api", options.ServiceName);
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

	[Theory]
	[InlineData("Users:JsonWebTokens:RefreshLifetime", "00:00:00", "RefreshLifetime")]
	[InlineData("Users:OAuthProviders:Google:ClientSecret", " ", "ClientSecret")]
	[InlineData("Shared:Mailing:SmtpPort", "65536", "SmtpPort")]
	[InlineData("Community:Realtime:ConnectionBufferCapacity", "0", "ConnectionBufferCapacity")]
	[InlineData("Payments:Stripe:WebhookSecret", "", "WebhookSecret")]
	public void ApiRejectsInvalidSettingsBeforeStartup(string key, string value, string field)
	{
		var builder = CreateBuilder();
		builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "api-settings.json"));
		builder.Configuration[key] = value;
		var context = ModuleRegistration.CreateContext(builder);

		var error = Assert.Throws<CadrException>(() => builder.RegisterApiModules(context));
		Assert.Contains(field, error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void BrokerRequiresManagementConnectionForServiceBusEmulator()
	{
		var builder = CreateBuilder();
		builder.Configuration["Shared:Messaging:AzureServiceBusConnectionString"] = "Endpoint=sb://localhost;UseDevelopmentEmulator=true;";

		var error = Assert.Throws<CadrException>(() => builder.AddBrokerMessaging());
		Assert.Contains("AzureServiceBusManagementConnectionString", error.Message, StringComparison.Ordinal);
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
