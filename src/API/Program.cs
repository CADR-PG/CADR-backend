using API.Documentation;
using API.Exceptions;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Community;
using Microsoft.AspNetCore.HttpOverrides;
using Payments.Stripe;
using Projects;
using Shared;
using Shared.Extensions;
using Shared.Messaging;
using Shared.Modules;
using Shop;
using Users;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsProduction())
{
	builder.Configuration.AddAzureKeyVault(
		new Uri($"https://{builder.Configuration["KeyVaultName"]}.vault.azure.net/"),
		new DefaultAzureCredential());

	builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

builder.AddBlobStorage();
builder.AddMessaging("api", handlesMessages: false);
var applicationContext = new ApplicationContext([
	new UsersModule(builder),
	new CommunityModule(builder),
	new PaymentsStripeModule(builder),
	new ProjectsModule(builder),
	new ShopModule(builder)
]);

builder.RegisterApiModules(applicationContext);
builder.Services.AddDocumentation();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
	options.ForwardedHeaders =
		ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

const string CorsPolicyName = "CADR";
builder.Services.AddCors(options =>
{
	options.AddPolicy(name: CorsPolicyName,
		policy =>
		{
			policy.WithOrigins("http://localhost:5173", "https://localhost:5173", "https://cadr.studio")
				.AllowAnyHeader()
				.AllowAnyMethod()
				.AllowCredentials();
		});
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
	await scope.ServiceProvider.InitializeInfrastructure(applicationContext, app.Lifetime.ApplicationStopping);
}

app.UseForwardedHeaders();

app.UseExceptionHandler();

if (app.Environment.IsProduction())
{
	app.UseHttpsRedirection();
}

app.MapDocumentation();

app.UseCors(CorsPolicyName);

app.UseAuthentication();
app.UseAuthorization();

app.MapEndpoints(applicationContext);

await app.RunAsync();