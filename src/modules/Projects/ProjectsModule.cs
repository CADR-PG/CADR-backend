using Azure.Identity;
using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Projects.Database;
using Projects.Entities;
using Shared.Endpoints;
using Shared.Modules;
using Shared.Settings;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Projects.Tests")]
namespace Projects;

public class ProjectsModule : IModule
{
	public static string Name => "Projects";

	public void Register(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;

		var postgreSqlSettings = configuration.GetSettings<PostgreSqlSettings>();
		services.AddDbContext<ProjectsDbContext>(options => options.UseNpgsql(postgreSqlSettings.ConnectionString, x => x.MigrationsHistoryTable("__EFMigrationsHistory", Name)));
		services.AddValidatorsFromAssemblyContaining<ProjectsModule>(includeInternalTypes: true);
		services.AddAzureClients(builder =>
		{
			var projectSettings = configuration.GetSection("Azure");
			var connectionString = projectSettings["StorageAccountConnectionString"];

			builder.AddBlobServiceClient(connectionString)
				.WithVersion(BlobClientOptions.ServiceVersion.V2025_07_05);
		});
	}

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
		=> endpoints.MapGeneratedEndpoints();

	public async ValueTask InitializeLocalEnvironment(IServiceProvider services, CancellationToken cancellationToken)
	{
		var dbContext = services.GetRequiredService<ProjectsDbContext>();
		await dbContext.Database.MigrateAsync(cancellationToken);

		var blobServiceClient = services.GetRequiredService<BlobServiceClient>();
		var containerClient = blobServiceClient.GetBlobContainerClient(AssetsFile.BlobContainerName);

		bool exists = await containerClient.ExistsAsync(cancellationToken);

		if (!exists)
			await containerClient.CreateAsync(cancellationToken: cancellationToken);
	}
}