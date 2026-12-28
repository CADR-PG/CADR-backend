using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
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

[assembly: InternalsVisibleTo("LocalSetup")]

namespace Shop;

public class ShopModule : IModule
{
	private static readonly BrokerSubscription UserRegistrations = new(UserRegistered.TopicName, Name);
	private static readonly BrokerSubscription PaymentChanges = new(PaymentStatusChanged.TopicName, Name, requiresSession: true);

	public static string Name => "Shop";

	public ShopModule(IHostApplicationBuilder builder)
	{
		builder.AddModuleDbContext<ShopDbContext>(Name);
	}

	public Task InitializeInfrastructureAsync(IServiceProvider services, CancellationToken cancellationToken)
		=> services.GetRequiredService<BlobServiceClient>().GetBlobContainerClient(GameVersion.BlobContainerName)
			.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

	public void RegisterApi(IHostApplicationBuilder builder)
	{
		var services = builder.Services;

		services.AddScoped<GameSnapshotService>();
		services.AddScoped<LibraryService>();
		services.AddScoped<ShopUserService>();
		services.AddScoped<WalletService>();
		services.AddScoped<WalletCurrencyService>();
		services.AddValidatorsFromAssemblyContaining<ShopModule>(includeInternalTypes: true);
		services.AddSingleton<FilesContainerClient>();
		services.ConfigureWolverine(options =>
		{
			UserRegistrations.Declare(options);
			PaymentChanges.Declare(options);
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

			PaymentChanges.Listen(options).ProcessInline();

			UserRegistrations.Listen(options)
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