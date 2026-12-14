using Azure.Identity;
using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payments.Contracts.Events;
using Shared.Endpoints;
using Shared.Modules;
using Shared.Settings;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;
using Shop.Core.Features;
using Shop.Core.Services;
using System.Runtime.CompilerServices;
using Users.Contracts.Events;
using Wolverine;
using Wolverine.AzureServiceBus;

namespace Shop.Core;

public class ShopModule : IModule
{
	public static string Name => "Shop";

	public void Register(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;

		AddDatabase(builder);
		services.AddScoped<AddGameToStoreHandler>();
		services.AddScoped<CreateSnapshotHandler>();
		services.AddScoped<PublishVersionHandler>();
		services.AddScoped<GameSnapshotService>();
		services.AddScoped<GetListOfGamesHandler>();
		services.AddScoped<BuyGameHandler>();
		services.AddScoped<GetUsersGamesLibraryHandler>();
		services.AddScoped<LibraryService>();
		services.AddScoped<ShopUserService>();
		services.AddScoped<WalletService>();
		services.AddScoped<WalletCurrencyService>();
		services.AddScoped<GetWalletBalanceHandler>();
		services.AddScoped<TopUpWalletHandler>();
		services.AddScoped<SetGamePricesHandler>();
		services.AddScoped<RefundOrderHandler>();
		services.AddScoped<GetMyOrdersHandler>();
		services.AddValidatorsFromAssemblyContaining<ShopModule>(includeInternalTypes: true);
		services.AddScoped<PlayGameHandler>();
		services.AddScoped<GetMostPopularGamesHandler>();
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

		AddDatabase(builder);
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

	public void RegisterFunctions(IHostApplicationBuilder builder) => AddDatabase(builder);

	internal static void ConfigureMessageHandlers(WolverineOptions options)
	{
		options.Discovery.IncludeAssembly(typeof(ShopModule).Assembly);

		options.CodeGeneration.AlwaysUseServiceLocationFor<ShopDbContext>();
	}

	private static void AddDatabase(IHostApplicationBuilder builder)
	{
		var postgreSqlSettings = builder.Configuration.GetSettings<PostgreSqlSettings>();
		builder.Services.AddDbContext<ShopDbContext>(options => options.UseNpgsql(postgreSqlSettings.ConnectionString,
			x => x.MigrationsHistoryTable("__EFMigrationsHistory", Name)));
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
	{
		var shop = endpoints.MapGroup(Name.ToLowerInvariant()).WithTags(Name);
		shop.Map<AddGameToStoreEndpoint>();
		shop.Map<CreateSnapshotEndpoint>();
		shop.Map<PublishVersionEndpoint>();
		shop.Map<GetListOfGamesEndpoint>();
		shop.Map<BuyGameEndpoint>();
		shop.Map<GetUsersGamesLibraryEndpoint>();
		shop.Map<GetWalletBalanceEndpoint>();
		shop.Map<TopUpWalletEndpoint>();
		shop.Map<SetGamePricesEndpoint>();
		shop.Map<RefundOrderEndpoint>();
		shop.Map<GetMyOrdersEndpoint>();
		shop.Map<PlayGameEndpoint>();
		shop.Map<GetMostPopularGamesEndpoint>();
	}

	public async ValueTask RunInDevelopmentMode(IServiceProvider services)
	{
		var dbContext = services.GetRequiredService<ShopDbContext>();
		await dbContext.Database.MigrateAsync();

		var blobServiceClient = services.GetRequiredService<BlobServiceClient>();
		var containerClient = blobServiceClient.GetBlobContainerClient(GameVersion.BlobContainerName);

		bool exists = await containerClient.ExistsAsync();

		if (!exists)
			await containerClient.CreateAsync();
	}
}