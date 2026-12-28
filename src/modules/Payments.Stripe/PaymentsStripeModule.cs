using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Stripe.Contracts;
using Payments.Stripe.Contracts.Commands;
using Payments.Stripe.Contracts.Events;
using Payments.Stripe.Database;
using Payments.Stripe.Services;
using Payments.Stripe.Settings;
using Shared.Endpoints;
using Shared.Messaging;
using Shared.Modules;
using Shared.Settings;
using Stripe;
using Users.Contracts.Events;
using Wolverine;
using Wolverine.AzureServiceBus;

namespace Payments.Stripe;

public class PaymentsStripeModule : IModule
{
	private static readonly BrokerSubscription UserRegistrations = new(UserRegistered.TopicName, Name);

	public static string Name => "Payments-Stripe";

	public PaymentsStripeModule(IHostApplicationBuilder builder)
	{
		builder.AddModuleDbContext<PaymentsStripeDbContext>(Name);
	}

	public void RegisterApi(IHostApplicationBuilder builder)
	{
		AddStripe(builder);
		builder.Services.ConfigureWolverine(options =>
		{
			RoutePaymentsCommands(options);
			options.PublishMessage<PaymentStatusChanged>().ToAzureServiceBusTopic(PaymentStatusChanged.TopicName);
			UserRegistrations.Declare(options);
		});
	}

	public void RegisterMessageBroker(IHostApplicationBuilder builder)
	{
		AddStripe(builder);

		builder.Services.ConfigureWolverine(options =>
		{
			ConfigureMessageHandlers(options);

			RoutePaymentsCommands(options);
			options.ListenToAzureServiceBusQueue(PaymentsQueues.Commands);
			UserRegistrations.Listen(options)
				.AddStickyHandler(typeof(Handlers.UserRegisteredHandler));
		});
	}

	private static void RoutePaymentsCommands(WolverineOptions options)
	{
		options.PublishMessage<CreateProduct>().ToAzureServiceBusQueue(PaymentsQueues.Commands);
		options.PublishMessage<RefundPayment>().ToAzureServiceBusQueue(PaymentsQueues.Commands);
	}

	internal static void ConfigureMessageHandlers(WolverineOptions options)
	{
		options.Discovery.IncludeAssembly(typeof(PaymentsStripeModule).Assembly);

		options.CodeGeneration.AlwaysUseServiceLocationFor<PaymentsStripeDbContext>();
		options.CodeGeneration.AlwaysUseServiceLocationFor<IPaymentsProvider>();
	}

	private static void AddStripe(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;

		var stripeClientSettings = configuration.GetSettings<StripeClientSettings>();
		services.AddSingleton<IStripeClient>(new StripeClient(stripeClientSettings.SecretApiKey));
		services.AddSettingsWithOptions<StripeClientSettings>(configuration);
		services.AddScoped<StripeCustomersService>();
		services.AddScoped<StripeProductsService>();
		services.AddScoped<IPaymentsProvider, PaymentsProvider>();
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
		=> endpoints.MapGeneratedEndpoints();
}