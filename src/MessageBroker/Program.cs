using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Community;
using Payments.Stripe;
using Projects;
using Shared;
using Shared.Messaging;
using Shared.Modules;
using Shop;
using Users;

var builder = Host.CreateApplicationBuilder(args);

if (builder.Environment.IsProduction())
{
	builder.Configuration.AddAzureKeyVault(
		new Uri($"https://{builder.Configuration["KeyVaultName"]}.vault.azure.net/"),
		new DefaultAzureCredential());

	builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

builder.AddMessaging("message-broker", handlesMessages: true);
var applicationContext = new ApplicationContext([
	UsersModule.Register(builder),
	ProjectsModule.Register(builder),
	ShopModule.Register(builder),
	CommunityModule.Register(builder),
	PaymentsStripeModule.Register(builder)
]);

builder.RegisterMessageBrokerModules(applicationContext);

using var host = builder.Build();
await host.RunAsync();