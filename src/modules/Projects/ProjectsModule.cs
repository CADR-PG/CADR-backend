using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Projects.Database;
using Projects.Entities;
using Shared.Endpoints;
using Shared.Modules;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Projects.Tests")]
[assembly: InternalsVisibleTo("LocalSetup")]
namespace Projects;

public class ProjectsModule : IModule
{
	public static string Name => "Projects";

	public static ProjectsModule Register(IHostApplicationBuilder builder)
	{
		builder.AddModuleDatabase<ProjectsDbContext>(Name);
		return new ProjectsModule();
	}

	public Task InitializeInfrastructureAsync(IServiceProvider services, CancellationToken cancellationToken)
		=> services.GetRequiredService<BlobServiceClient>().GetBlobContainerClient(AssetsFile.BlobContainerName)
			.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

	public void RegisterApi(IHostApplicationBuilder builder)
	{
		var services = builder.Services;
		var configuration = builder.Configuration;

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
}