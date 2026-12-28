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

internal readonly record struct MoveFile(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid FileId,
	[FromBody] MoveFile.Data Body,
	[FromServices] ProjectsDbContext DbContext)
{
	internal record Data(Guid TargetDirectoryId);
}

internal sealed class MoveFileEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Files;
	public static string Route => "{ProjectId}/assets/file/{FileId}/move";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.AddValidation<MoveFile.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`ProjectAssetsFileNotFound`")
		.ProducesError(400, "`DirectoryNotFound`");

	// TODO: dodanie walidacji czy folder istnieje
	public static async Task<IResult> Handle([AsParameters] MoveFile request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var fileId = request.FileId;
		var body = request.Body;

		if (await request.DbContext.AssetsDirectories
			.OutsideProject(projectId)
			.InDirectory(body.TargetDirectoryId)
			.AnyAsync(cancellationToken))
			return new ErrorResult("DirectoryNotFound", "Target directory does not exist.");

		var file = await request.DbContext.AssetsFiles.InProject(projectId).ById(fileId).FirstOrDefaultAsync(cancellationToken);

		if (file is null or { DirectoryId: null })
			return new ErrorResult("ProjectAssetsFileNotFound", "Project assets file does not exists", 404);

		file.DirectoryId = body.TargetDirectoryId;
		file.LastModifiedAt = DateTime.UtcNow;
		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}

internal sealed class MoveFileValidator : AbstractValidator<MoveFile.Data>
{
	public MoveFileValidator()
	{
		RuleFor(x => x.TargetDirectoryId).NotEmpty();
	}
}