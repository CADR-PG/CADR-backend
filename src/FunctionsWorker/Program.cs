using Community;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Projects;
using Shared;
using Shared.Extensions;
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
	builder.AddProductionServices();

var applicationContext = new ApplicationContext([
	new UsersModule(builder),
	new ProjectsModule(builder),
	new ShopModule(builder),
	new CommunityModule(builder)
]);

builder.RegisterFunctionsModules(applicationContext);

using var host = builder.Build();
await host.RunAsync();