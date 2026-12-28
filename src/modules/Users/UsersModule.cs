using FluentValidation;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Endpoints;
using Shared.Modules;
using Shared.Services;
using Shared.Settings;
using System.Runtime.CompilerServices;
using Users.Clients.Github;
using Users.Clients.IpApi;
using Users.Contracts;
using Users.Contracts.Events;
using Users.Database;
using Users.Services;
using Users.Settings;
using Wolverine;
using Wolverine.AzureServiceBus;

[assembly: InternalsVisibleTo("Users.Tests")]
[assembly: InternalsVisibleTo("LocalSetup")]
[assembly: InternalsVisibleTo("LocalSetup.Tests")]
namespace Users;

public class UsersModule : IModule
{
	public static string Name => "Users";

	public static UsersModule Register(IHostApplicationBuilder builder)
	{
		builder.AddModuleDatabase<UsersDbContext>(Name);
		builder.Services.AddScoped<IUsersProvider, UsersProvider>();
		return new UsersModule();
	}

	public void ConfigureApiMessaging(WolverineOptions options)
		=> options.PublishMessage<UserRegistered>().ToAzureServiceBusTopic(UserRegistered.TopicName);

	public void RegisterApi(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;
		var isProduction = builder.Environment.IsProduction();

		services.AddSettingsWithOptions<JwtSettings>(configuration);
		services.AddMailingService(configuration);
		services.AddSnowflakeIdProvider(configuration);
		services.AddSingleton<ITokenProvider, JwtTokenProvider>();
		services.AddScoped<UserMailingService>();
		services.AddScoped<UserRegistrationService>();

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
		// Message handlers of other modules inject IUsersProvider. Its implementation is internal, so Wolverine's
		// generated code cannot construct it and has to resolve it from the scoped container.
		builder.Services.ConfigureWolverine(options => options.CodeGeneration.AlwaysUseServiceLocationFor<IUsersProvider>());
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
		=> endpoints.MapGeneratedEndpoints();
}