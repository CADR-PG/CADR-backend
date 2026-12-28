using Azure.Storage.Blobs;
using Community.Avatars;
using Community.Services;
using LocalSetup;
using LocalSetup.Seeders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Shared.Modules;
using Shared.Services;
using Shared.Settings;
using Shop.Services;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
	Args = args,
	ContentRootPath = AppContext.BaseDirectory
});

if (!builder.Environment.IsEnvironment("Docker") && !builder.Environment.IsDevelopment())
{
	throw new InvalidOperationException("LocalSetup requires DOTNET_ENVIRONMENT=Development or Docker.");
}

var connectionString = builder.Configuration.GetSettings<PostgreSqlSettings>().ConnectionString;
var database = new NpgsqlConnectionStringBuilder(connectionString);
if (database.Host is not ("localhost" or "127.0.0.1" or "cadr.postgres") || database.Database != "cadr")
{
	throw new InvalidOperationException("LocalSetup only accepts the local cadr database.");
}

var storage = new BlobServiceClient(
	builder.Configuration["Azure:StorageAccountConnectionString"],
	new BlobClientOptions(BlobClientOptions.ServiceVersion.V2025_07_05));
if (storage.Uri.Host is not ("localhost" or "127.0.0.1" or "cadr.azurite") || storage.AccountName != "devstoreaccount1")
{
	throw new InvalidOperationException("LocalSetup only accepts the local Azurite emulator.");
}

var applicationContext = ModuleRegistration.CreateContext(builder);
RegisterServices(builder, storage);

using var host = builder.Build();
await host.StartAsync();

var cancellationToken = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
await using var scope = host.Services.CreateAsyncScope();
var services = scope.ServiceProvider;
await services.InitializeInfrastructureAsync(applicationContext, cancellationToken);
await BlobStorageSeeder.ConfigureCorsAsync(storage, cancellationToken);
await services.GetRequiredService<LocalSetupRunner>().RunAsync(cancellationToken);

Console.WriteLine($"Local setup complete ({builder.Environment.EnvironmentName}).");
await host.StopAsync();

static void RegisterServices(HostApplicationBuilder builder, BlobServiceClient storage)
{
	var services = builder.Services;
	services.AddSingleton(storage);
	services.AddSingleton<AvatarStorage>();
	services.AddSnowflakeIdProvider(builder.Configuration);
	services.AddScoped<UserProfilesSynchronizer>();
	services.AddScoped<ShopUsersSynchronizer>();
	services.AddScoped<LocalSetupRunner>();
}
