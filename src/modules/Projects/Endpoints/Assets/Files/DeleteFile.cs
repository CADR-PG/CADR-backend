using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Shared.Endpoints;
using Shared.Endpoints.Results;

namespace Projects.Endpoints.Assets.Files;


internal readonly record struct DeleteFile(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid FileId,
	[FromServices] ProjectsDbContext DbContext);

internal sealed class DeleteFileEndpoint : IDeleteEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Files;
	public static string Route => "{ProjectId}/assets/files/{FileId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`ProjectAssetsFileNotFound`");

	// TODO: zmiany zwiazane z DeleteDirectory.cs
	public static async Task<IResult> Handle([AsParameters] DeleteFile request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var fileId = request.FileId;

		var deletedCount = await request.DbContext.AssetsFiles
			.InProject(projectId)
			.ById(fileId)
			.ExecuteUpdateAsync(stc => stc.SetProperty(af => af.DirectoryId, null as Guid?), cancellationToken);

		return deletedCount == 1
			? Results.NoContent()
			: new ErrorResult("ProjectAssetsFileNotFound", "Project assets file does not exists", 404);
	}
}