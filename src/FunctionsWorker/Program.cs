using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Community;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Projects;
using Shared;
using Shared.Modules;
using Shop;
using Users;

var builder = FunctionsApplication.CreateBuilder(args);

// The worker's working directory is not the app directory, so environment-specific settings are loaded explicitly.
// Environment variables (Function App settings) are re-added afterward to keep their precedence over the file.
builder.Configuration
	.AddJsonFile(
		Path.Combine(AppContext.BaseDirectory, $"appsettings.{builder.Environment.EnvironmentName}.json"),
		optional: true,
		reloadOnChange: false)
	.AddEnvironmentVariables();

if (builder.Environment.IsProduction())
{
	builder.Configuration.AddAzureKeyVault(
		new Uri($"https://{builder.Configuration["KeyVaultName"]}.vault.azure.net/"),
		new DefaultAzureCredential());

	builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

var applicationContext = new ApplicationContext([
	UsersModule.Register(builder),
	ProjectsModule.Register(builder),
	ShopModule.Register(builder),
	CommunityModule.Register(builder)
]);

builder.RegisterFunctionsModules(applicationContext);

using var host = builder.Build();
await host.RunAsync();