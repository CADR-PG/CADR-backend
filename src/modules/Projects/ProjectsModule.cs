using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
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

	public ProjectsModule(IHostApplicationBuilder builder)
	{
		builder.AddModuleDbContext<ProjectsDbContext>(Name);
	}

	public Task InitializeInfrastructureAsync(IServiceProvider services, CancellationToken cancellationToken)
		=> services.GetRequiredService<BlobServiceClient>().GetBlobContainerClient(AssetsFile.BlobContainerName)
			.CreateIfNotExistsAsync(cancellationToken: cancellationToken);

	public void RegisterApi(IHostApplicationBuilder builder)
		=> builder.Services.AddValidatorsFromAssemblyContaining<ProjectsModule>(includeInternalTypes: true);

	public void MapEndpoints(IEndpointRouteBuilder endpoints)
		=> endpoints.MapGeneratedEndpoints();
}