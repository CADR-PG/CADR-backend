using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Projects.Entities;
using Projects.ReadModels;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using System.Runtime.InteropServices.JavaScript;

namespace Projects.Endpoints.Assets;

internal readonly record struct GetProjectAssets(
	[FromRoute] Guid ProjectId,
	[FromServices] ProjectsDbContext DbContext);

internal sealed class GetProjectAssetsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Assets;
	public static string Route => "{ProjectId}/assets";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<ProjectsAssetsReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`ProjectNotFound`");

	public static async Task<IResult> Handle([AsParameters] GetProjectAssets request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;

		var assets = await request.DbContext.AssetsDirectories
			.Include(x => x.Files)
			.InProject(projectId)
			.ToListAsync(cancellationToken);

		if (assets.Count == 0)
			return new ErrorResult("ProjectNotFound", "Project does not exist", 404);

		var readModel = new ProjectsAssetsReadModel { Assets = BuildDirectoryReadModel(assets.First(x => x.IsRoot)) };

		return Results.Ok(readModel);

		ProjectsAssetsReadModel.Directory BuildDirectoryReadModel(AssetsDirectory directory)
		{
			return new ProjectsAssetsReadModel.Directory
			{
				Id = directory.Id,
				Name = directory.Name,
				CreatedAt = directory.CreatedAt,
				LastModifiedAt = directory.LastModifiedAt,
				Directories = assets.Where(ad => ad.DirectoryId == directory.Id).Select(BuildDirectoryReadModel),
				Files = directory.Files.Select(af => new ProjectsAssetsReadModel.File
				{
					Id = af.Id,
					Name = af.Name,
					SizeInBytes = af.SizeInBytes,
					CreatedAt = af.CreatedAt,
					LastModifiedAt = af.LastModifiedAt,
				})
			};
		}
	}
}