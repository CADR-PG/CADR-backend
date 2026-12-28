using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Stripe.Contracts.Events;
using Shared.Endpoints;
using Shared.Messaging;
using Shared.Modules;
using Shop.Database;
using Shop.Entities.Catalog;
using Shop.Services;
using System.Runtime.CompilerServices;
using Users.Contracts.Events;
using Wolverine;
using Wolverine.AzureServiceBus;

[assembly: InternalsVisibleTo("LocalSetup")]

namespace Shop;

public class ShopModule : IModule
{
	public static string Name => "Shop";

	public static ShopModule Register(IHostApplicationBuilder builder)
	{
		builder.AddModuleDatabase<ShopDbContext>(Name);
		return new ShopModule();
	}

	public Task InitializeInfrastructureAsync(IServiceProvider services, CancellationToken cancellationToken)
		=> services.GetRequiredService<BlobServiceClient>().GetBlobContainerClient(GameVersion.BlobContainerName)
			.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

	public void ConfigureApiMessaging(WolverineOptions options)
	{
		options.DeclareBrokerSubscription(UserRegistered.TopicName, Name);
		options.DeclareBrokerSubscription(PaymentStatusChanged.TopicName, Name, requiresSession: true);
	}

	public void RegisterApi(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;

		services.AddScoped<GameSnapshotService>();
		services.AddScoped<LibraryService>();
		services.AddScoped<ShopUserService>();
		services.AddScoped<WalletService>();
		services.AddScoped<WalletCurrencyService>();
		services.AddValidatorsFromAssemblyContaining<ShopModule>(includeInternalTypes: true);
		services.AddSingleton<FilesContainerClient>();
		services.AddAzureClients(builder =>
		{
			var projectSettings = configuration.GetSection("Azure");
			var connectionString = projectSettings["StorageAccountConnectionString"];
			builder.AddBlobServiceClient(connectionString)
				.WithVersion(BlobClientOptions.ServiceVersion.V2025_07_05);
		});
	}

	public void RegisterMessageBroker(IHostApplicationBuilder builder)
	{
		var services = builder.Services;

		services.AddScoped<LibraryService>();
		services.AddScoped<ShopUserService>();
		services.AddScoped<WalletService>();

		services.ConfigureWolverine(options =>
		{
			ConfigureMessageHandlers(options);

			options.ListenToAzureServiceBusSubscription(Name.ToLowerInvariant())
				.FromTopic(PaymentStatusChanged.TopicName)
				.RequireSessions()
				.ProcessInline();

			options.ListenToAzureServiceBusSubscription(Name.ToLowerInvariant())
				.FromTopic(UserRegistered.TopicName)
				.AddStickyHandler(typeof(Handlers.UserRegisteredHandler));
		});
	}

	internal static void ConfigureMessageHandlers(WolverineOptions options)
	{
		options.Discovery.IncludeAssembly(typeof(ShopModule).Assembly);

		options.CodeGeneration.AlwaysUseServiceLocationFor<ShopDbContext>();
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
		=> endpoints.MapGeneratedEndpoints();
}