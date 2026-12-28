using Community;
using Payments.Stripe;
using Projects;
using Shared;
using Shared.Extensions;
using Shared.Messaging;
using Shared.Modules;
using Shop;
using Users;

var builder = Host.CreateApplicationBuilder(args);

if (builder.Environment.IsProduction())
	builder.AddProductionServices();

builder.AddBrokerMessaging();

var applicationContext = new ApplicationContext([
	new UsersModule(builder),
	new ProjectsModule(builder),
	new ShopModule(builder),
	new CommunityModule(builder),
	new PaymentsStripeModule(builder)
]);

builder.RegisterMessageBrokerModules(applicationContext);

using var host = builder.Build();
await host.RunAsync();