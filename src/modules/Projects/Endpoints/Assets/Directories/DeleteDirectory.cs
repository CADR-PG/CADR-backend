using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Shared.Endpoints;
using Shared.Endpoints.Results;

namespace Projects.Endpoints.Assets.Directories;


internal readonly record struct DeleteDirectory(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid DirectoryId,
	[FromServices] ProjectsDbContext DbContext);

internal sealed class DeleteDirectoryEndpoint : IDeleteEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Directories;
	public static string Route => "{ProjectId}/assets/directories/{DirectoryId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`ProjectAssetsDirectoryNotFound`");

	// TODO: trzeba usuwanie przenieść do workera w pamięci np HttpTrigger:
	// zgodnie z konfiguracją ef core pliki mają ustawiane null na directoryId, jak folder i jego subfoldery są usuwane
	// worker może zbierać te z directoryId np. co 5 minut i usuwać z bloba
	// zapewni to lepszy UX bo query to jedno query do bazy a nie rekurencyjne calle do bazy
	// PS. baza sama kaskadowo usunie subdirectories dla directory
	// TODO: błąd dla roota??
	public static async Task<IResult> Handle([AsParameters] DeleteDirectory request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var directoryId = request.DirectoryId;

		var deletedCount = await request.DbContext.AssetsDirectories
			.InProject(projectId)
			.ById(directoryId)
			.ExecuteDeleteAsync(cancellationToken);

		return deletedCount == 1
			? Results.NoContent()
			: new ErrorResult("ProjectAssetsDirectoryNotFound", "Project assets directory does not exist");
	}
}