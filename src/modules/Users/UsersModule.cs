using FluentValidation;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Endpoints;
using Shared.Modules;
using Shared.Services;
using Shared.Settings;
using System.Runtime.CompilerServices;
using Users.Contracts;
using Users.Contracts.Events;
using Users.Clients.Github;
using Users.Clients.IpApi;
using Users.Database;
using Users.Database.Seeding;
using Users.Services;
using Users.Settings;
using Wolverine;
using Wolverine.AzureServiceBus;

[assembly: InternalsVisibleTo("Users.Tests")]

namespace Users;

public class UsersModule : IModule
{
	public static string Name => "Users";

	public void Register(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;
		var isProduction = builder.Environment.IsProduction();

		AddDatabase(builder);
		AddUsersProvider(builder);
		services.AddSettingsWithOptions<JwtSettings>(configuration);
		services.AddMailingService(configuration);
		services.AddSnowflakeIdProvider(configuration);
		services.AddSingleton<ITokenProvider, JwtTokenProvider>();
		services.AddScoped<UserMailingService>();
		services.AddScoped<UserRegistrationService>();
		services.ConfigureWolverine(options => options.PublishMessage<UserRegistered>().ToAzureServiceBusTopic(UserRegistered.TopicName));

		services.AddSingleton(new CookieTokenStorage(
			sameSiteMode: isProduction ? SameSiteMode.Lax : SameSiteMode.None
		));

		services.AddValidatorsFromAssemblyContaining<UsersModule>(includeInternalTypes: true);

		services.RegisterIpApiClient();
		services.RegisterGithubOAuthClient(configuration);
		services.RegisterGithubClient();

		var googleSettings = configuration.GetSettings<GoogleClientSettings>();
		services.AddSingleton<GoogleAuthorizationCodeFlow.Initializer>(sp =>
			new GoogleAuthorizationCodeFlow.Initializer
			{
				ClientSecrets = new ClientSecrets
				{
					ClientId = googleSettings.ClientId,
					ClientSecret = googleSettings.ClientSecret
				}
			});

		var jwtSettings = configuration.GetSettings<JwtSettings>();
		services.AddAuthentication().AddJwtBearer(options =>
		{
			options.MapInboundClaims = false;
			options.TokenValidationParameters = JwtTokenProvider.GetAccessTokenValidationParameters(jwtSettings);
			options.Events = new JwtBearerEvents
			{
				OnMessageReceived = context =>
				{
					context.Token = context.Request.Cookies[CookieTokenStorage.AccessTokenCookieKey];
					return Task.CompletedTask;
				},
				OnChallenge = context =>
				{
					context.HandleResponse();
					return SharedErrors.UnauthorizedError.ExecuteAsync(context.HttpContext);
				},
			};
		});
		services.AddAuthorization();
	}

	public void RegisterMessageBroker(IHostApplicationBuilder builder)
	{
		AddDatabase(builder);
		AddUsersProvider(builder);

		// Message handlers of other modules inject IUsersProvider. Its implementation is internal, so Wolverine's
		// generated code cannot construct it and has to resolve it from the scoped container.
		builder.Services.ConfigureWolverine(options => options.CodeGeneration.AlwaysUseServiceLocationFor<IUsersProvider>());
	}

	/// <summary>Functions of other modules inject <see cref="IUsersProvider" />.</summary>
	public void RegisterFunctions(IHostApplicationBuilder builder)
	{
		AddDatabase(builder);
		AddUsersProvider(builder);
	}

	private static void AddUsersProvider(IHostApplicationBuilder builder)
		=> builder.Services.AddScoped<IUsersProvider, UsersProvider>();

	private static void AddDatabase(IHostApplicationBuilder builder)
	{
		var postgreSqlSettings = builder.Configuration.GetSettings<PostgreSqlSettings>();
		builder.Services.AddDbContext<UsersDbContext>(options => options.UseNpgsql(postgreSqlSettings.ConnectionString,
			x => x.MigrationsHistoryTable("__EFMigrationsHistory", Name)));
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
		=> endpoints.MapGeneratedEndpoints();

	public async ValueTask InitializeLocalEnvironment(IServiceProvider services, CancellationToken cancellationToken)
	{
		var dbContext = services.GetRequiredService<UsersDbContext>();
		await dbContext.Database.MigrateAsync(cancellationToken);

		await new UsersDatabaseSeeder(dbContext).SeedAsync(cancellationToken);
	}
}