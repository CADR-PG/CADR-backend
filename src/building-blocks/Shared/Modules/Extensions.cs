using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shared.Settings;
using Wolverine;

namespace Shared.Modules;

public static class Extensions
{
	public static void AddModuleDatabase<TContext>(this IHostApplicationBuilder builder, string schema)
		where TContext : DbContext
	{
		var settings = builder.Configuration.GetSettings<PostgreSqlSettings>();
		builder.Services.AddDbContext<TContext>(options => options.UseNpgsql(settings.ConnectionString,
			x => x.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema)));

		// IEnumerable<DbContext> preserves module order and reuses the scoped contexts used by seeders.
		builder.Services.AddScoped<DbContext>(services => services.GetRequiredService<TContext>());
	}

	/// <summary>Run in a service scope. Migrate in registration order before creating module resources.</summary>
	public static async Task InitializeInfrastructureAsync(this IServiceProvider services, ApplicationContext applicationContext,
		CancellationToken cancellationToken)
	{
		var logger = services.GetRequiredService<ILogger<ApplicationContext>>();
		foreach (var db in services.GetServices<DbContext>())
		{
			if (logger.IsEnabled(LogLevel.Information))
				logger.LogInformation("Migrating {DbContext}", db.GetType().Name);
			await db.Database.MigrateAsync(cancellationToken);
		}

		foreach (var module in applicationContext.Modules)
			await module.InitializeInfrastructureAsync(services, cancellationToken);
	}

	public static void RegisterApiModules(this IHostApplicationBuilder builder, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
		{
			module.RegisterApi(builder);
			builder.Services.ConfigureWolverine(module.ConfigureApiMessaging);
		}
	}

	public static void RegisterMessageBrokerModules(this IHostApplicationBuilder builder, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.RegisterMessageBroker(builder);
	}

	public static void RegisterFunctionsModules(this IHostApplicationBuilder builder, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.RegisterFunctions(builder);
	}

	public static void MapEndpoints(this IEndpointRouteBuilder endpoints, ApplicationContext applicationContext)
	{
		foreach (var module in applicationContext.Modules)
			module.MapEndpoints(endpoints);
	}
}
