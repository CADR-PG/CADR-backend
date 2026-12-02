using Azure.Storage.Blobs;
using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Realtime;
using Community.Core.Services;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Endpoints.Requests;
using Shared.Modules;
using Shared.Services;
using Shared.Settings;
using System.Runtime.CompilerServices;
using Users.Contracts.Events;
using Wolverine;
using Wolverine.AzureServiceBus;

[assembly: InternalsVisibleTo("Community.Tests")]
namespace Community.Core;

public class CommunityModule : IModule
{
	public static string Name => "Community";

	private static readonly (string Feature, string Tag)[] EndpointSections =
	[
		("UserProfiles", $"{Name} - User profiles"),
		("UserSettings", $"{Name} - User settings"),
		("Friends", $"{Name} - Friends"),
		("FriendRequests", $"{Name} - Friend requests"),
		("UserBlocks", $"{Name} - Blocked users"),
		("Chats", $"{Name} - Chats"),
		("ChatParticipants", $"{Name} - Chat participants"),
		("ChatMessages", $"{Name} - Chat messages"),
		("Realtime", $"{Name} - Realtime"),
	];

	public void Register(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;

		AddDatabase(builder);

		services.AddTimeProvider();
		services.AddSnowflakeIdProvider(configuration);
		services.AddScoped<FriendshipsService>();
		AddAvatars(builder);
		AddRealtime(builder);

		services.RegisterHttpRequestHandlers<CommunityModule>();
		services.AddValidatorsFromAssemblyContaining<CommunityModule>(includeInternalTypes: true);
	}

	public void RegisterMessageBroker(IHostApplicationBuilder builder)
	{
		AddDatabase(builder);

		builder.Services.ConfigureWolverine(options =>
		{
			ConfigureMessageHandlers(options);
			options.ListenToAzureServiceBusSubscription(Name.ToLowerInvariant()).FromTopic(UserRegistered.TopicName);
		});
	}

	public void RegisterFunctions(IHostApplicationBuilder builder) => AddDatabase(builder);

	internal static void ConfigureMessageHandlers(WolverineOptions options)
	{
		options.Discovery.IncludeAssembly(typeof(CommunityModule).Assembly);

		// real-time notifications are delivered by the API instances the users are connected to - see ConfigureRealtime
		options.Discovery.CustomizeHandlerDiscovery(query => query.Excludes.InNamespace(typeof(RealtimeNotificationHandler).Namespace!));

		// DbContextOptions are registered by an opaque factory, so generated handler code has to resolve the DbContext
		// from the scoped container. Wolverine allows it automatically only for DbContexts registered before UseWolverine().
		options.CodeGeneration.AlwaysUseServiceLocationFor<CommunityDbContext>();
	}

	/// <summary>Avatars are stored in Azure Blob Storage (<c>Azure:StorageAccountConnectionString</c>) - API only.</summary>
	private static void AddAvatars(IHostApplicationBuilder builder)
	{
		var services = builder.Services;

		services.AddAzureClients(clients => clients
			.AddBlobServiceClient(builder.Configuration.GetSection("Azure")["StorageAccountConnectionString"])
			.WithVersion(BlobClientOptions.ServiceVersion.V2025_07_05));
		services.AddSingleton<AvatarStorage>();
		services.AddSingleton<AvatarUrls>();
	}

	/// <summary>Server-Sent Events (<c>GET /community/events</c>) - API only.</summary>
	private static void AddRealtime(IHostApplicationBuilder builder)
	{
		var services = builder.Services;

		services.AddSettingsWithOptions<RealtimeSettings>(builder.Configuration);
		services.AddSingleton<RealtimeConnectionRegistry>();
		services.AddHostedService<RealtimeHeartbeatService>();
		services.AddScoped<IRealtimePublisher, RealtimePublisher>();
		services.AddScoped<ChatRealtimeNotifier>();

		var settings = builder.Configuration.GetSection(RealtimeSettings.SectionName).Get<RealtimeSettings>() ?? new RealtimeSettings();
		services.ConfigureWolverine(options => ConfigureRealtime(options, settings));
	}

	/// <summary>
	/// Every API instance listens to its own subscription of the real-time topic, so every instance receives every notification
	/// and delivers it only to the recipients connected to it (<see cref="RealtimeNotificationHandler" />).
	/// Notifications are best effort - neither the sender (outbox) nor the listener (inbox) is durable.
	/// </summary>
	/// <remarks>
	/// The subscription is created on startup, so the API needs the <c>Manage</c> claim on Azure Service Bus
	/// and <c>Shared:Messaging:AutoProvision</c> enabled. Subscriptions of stopped instances are deleted by Azure Service Bus when idle.
	/// Explicit endpoint modes override the durable inbox/outbox policies of <c>Shared.Messaging.Extensions.AddMessaging</c>.
	/// </remarks>
	internal static void ConfigureRealtime(WolverineOptions options, RealtimeSettings settings)
	{
		options.Discovery.IncludeType(typeof(RealtimeNotificationHandler));

		options.PublishMessage<RealtimeNotification>()
			.ToAzureServiceBusTopic(RealtimeNotification.TopicName)
			.BufferedInMemory();

		options.ListenToAzureServiceBusSubscription(settings.SubscriptionName, subscription =>
			{
				subscription.AutoDeleteOnIdle = TimeSpan.FromMinutes(5); // minimum allowed by Azure Service Bus
				subscription.DefaultMessageTimeToLive = settings.MessageTimeToLive;
			})
			.FromTopic(RealtimeNotification.TopicName)
			.BufferedInMemory()
			// keeps the order of events (handling is only a channel write, so there is nothing to parallelize)
			.Sequential();
	}

	private static void AddDatabase(IHostApplicationBuilder builder)
	{
		var postgreSqlSettings = builder.Configuration.GetSettings<PostgreSqlSettings>();
		builder.Services.AddDbContext<CommunityDbContext>(options => options.UseNpgsql(postgreSqlSettings.ConnectionString,
			x => x.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Name)));
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
	{
		var group = endpoints.MapGroup(string.Empty);

		var featuresNamespace = $"{typeof(CommunityModule).Namespace}.Features";
		var sectionNamespaces = EndpointSections
			.Select(section => $"{featuresNamespace}.{section.Feature}")
			.ToHashSet(StringComparer.Ordinal);

		foreach (var (feature, tag) in EndpointSections)
		{
			var sectionNamespace = $"{featuresNamespace}.{feature}";
			group.MapGroup(string.Empty)
				.WithTags(tag)
				.MapEndpoints<CommunityModule>(type => type.Namespace == sectionNamespace);
		}

		group.MapGroup(string.Empty)
			.WithTags(Name)
			.MapEndpoints<CommunityModule>(type => type.Namespace is null || !sectionNamespaces.Contains(type.Namespace));
	}

	public async ValueTask RunInDevelopmentMode(IServiceProvider services)
	{
		await services.GetRequiredService<AvatarStorage>().CreateContainerIfNotExists(CancellationToken.None);

		var dbContext = services.GetRequiredService<CommunityDbContext>();

		if (!dbContext.Database.GetMigrations().Any()) return;

		await dbContext.Database.MigrateAsync();
	}
}