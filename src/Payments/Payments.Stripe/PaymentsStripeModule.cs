using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Contracts;
using Payments.Contracts.Commands;
using Payments.Contracts.Events;
using Payments.Stripe.Database;
using Payments.Stripe.Features;
using Payments.Stripe.Messages;
using Payments.Stripe.Services;
using Payments.Stripe.Settings;
using Shared.Endpoints;
using Shared.Modules;
using Shared.Settings;
using Stripe;
using Users.Contracts.Events;
using Wolverine;
using Wolverine.AzureServiceBus;

namespace Payments.Stripe;

public class PaymentsStripeModule : IModule
{
	public static string Name => "Payments-Stripe";

	public void Register(IHostApplicationBuilder builder)
	{
		var services = builder.Services;

		AddDatabase(builder);
		AddStripe(builder);

		services.AddScoped<IPaymentsProvider, PaymentsProvider>();
		services.AddScoped<CreateCustomerHandler>();
		services.AddScoped<PayHandler>();
		services.AddScoped<StripeWebhookHandler>();

		services.ConfigureWolverine(options =>
		{
			RoutePaymentsCommands(options);
			options.PublishMessage<StripeEventReceived>().ToAzureServiceBusQueue(StripeEventReceived.QueueName);
		});
	}

	public void RegisterMessageBroker(IHostApplicationBuilder builder)
	{
		AddDatabase(builder);
		AddStripe(builder);

		builder.Services.ConfigureWolverine(options =>
		{
			ConfigureMessageHandlers(options);

			RoutePaymentsCommands(options);
			options.ListenToAzureServiceBusQueue(PaymentsQueues.Commands);
			options.ListenToAzureServiceBusQueue(StripeEventReceived.QueueName);
			options.ListenToAzureServiceBusSubscription(Name.ToLowerInvariant())
				.FromTopic(UserRegistered.TopicName)
				.AddStickyHandler(typeof(Handlers.UserRegisteredHandler));

			options.PublishMessage<PaymentSucceeded>().ToAzureServiceBusTopic(PaymentSucceeded.TopicName);
			options.PublishMessage<PaymentFailed>().ToAzureServiceBusTopic(PaymentFailed.TopicName);
			options.PublishMessage<PaymentRefunded>().ToAzureServiceBusTopic(PaymentRefunded.TopicName);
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
	}

	private static void AddDatabase(IHostApplicationBuilder builder)
	{
		var postgreSqlSettings = builder.Configuration.GetSettings<PostgreSqlSettings>();
		builder.Services.AddDbContext<PaymentsStripeDbContext>(options => options.UseNpgsql(postgreSqlSettings.ConnectionString,
			x => x.MigrationsHistoryTable("__EFMigrationsHistory", Name)));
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
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
	{
		var payments = endpoints.MapGroup(Name.ToLowerInvariant()).WithTags(Name);
		payments.Map<CreateCustomerEndpoint>();
		payments.Map<PayEndpoint>();
		payments.Map<StripeWebhookEndpoint>();
	}

	public async ValueTask RunInDevelopmentMode(IServiceProvider services)
	{
		var dbContext = services.GetRequiredService<PaymentsStripeDbContext>();
		await dbContext.Database.MigrateAsync();
	}
}