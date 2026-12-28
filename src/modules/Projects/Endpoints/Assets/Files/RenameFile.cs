using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;

namespace Projects.Endpoints.Assets.Files;

internal readonly record struct RenameFile(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid FileId,
	[FromBody] RenameFile.Data Body,
	[FromServices] ProjectsDbContext DbContext)
{
	internal record Data(string Name);
}

internal sealed class RenameFileEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Files;
	public static string Route => "{ProjectId}/assets/files/{FileId}/rename";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.AddValidation<RenameFile.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`Unauthorize`")
		.ProducesError(404, "`ProjectAssetsFileNotFound`")
		.ProducesError(409, "`AssetNameConflict`");

	public static async Task<IResult> Handle([AsParameters] RenameFile request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var fileId = request.FileId;
		var body = request.Body;

		var file = await request.DbContext.AssetsFiles.InProject(projectId).ById(fileId).FirstOrDefaultAsync(cancellationToken);
		if (file is null)
			return new ErrorResult("ProjectAssetsFileNotFound", "Project assets file does not exists", 404);

		if (await request.DbContext.AssetsFiles
			.ExcludingId(fileId)
			.InProject(projectId)
			.InDirectory(file.Id)
			.ByName(body.Name)
			.AnyAsync(cancellationToken))
			return new ErrorResult("AssetNameConflict", "Asset with the same name already exists.", 409);

		file.Name = body.Name;
		file.LastModifiedAt = DateTime.UtcNow;

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}

internal sealed class RenameFileValidator : AbstractValidator<RenameFile.Data>
{
	public RenameFileValidator()
	{
		RuleFor(x => x.Name).NotEmpty();
	}
}