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

namespace Projects.Endpoints.Assets.Directories;

internal readonly record struct MoveDirectory(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid DirectoryId,
	[FromBody] MoveDirectory.Data Body,
	[FromServices] ProjectsDbContext DbContext)
{
	internal record Data(Guid TargetDirectoryId);
}

internal sealed class MoveDirectoryEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Directories;
	public static string Route => "{ProjectId}/assets/directories/{DirectoryId}/move";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.AddValidation<MoveDirectory.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`DirectoryNotFound`, `ProjectAssetsDirectoryNotFound`, `InvalidTargetDictionary`");

	public static async Task<IResult> Handle([AsParameters] MoveDirectory request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var directoryId = request.DirectoryId;
		var body = request.Body;

		if (await request.DbContext.AssetsDirectories
			.OutsideProject(projectId)
			.InDirectory(body.TargetDirectoryId)
			.AnyAsync(cancellationToken))
			return new ErrorResult("DirectoryNotFound", "The target directory does not exist.");

		var directory = await request.DbContext.AssetsDirectories
			.InProject(projectId)
			.ById(directoryId)
			.FirstOrDefaultAsync(cancellationToken);

		if (directory is null or { DirectoryId: null })
			return new ErrorResult("ProjectAssetsDirectoryNotFound", "The directory to be moved does not exist.");

		if (directory.IsRoot)
			return new ErrorResult("InvalidTargetDictionary", "The root dictionary cannot be moved.");

		// TODO: disallow move dictionary to their subdictionaries !IMPORTANT

		directory.DirectoryId = body.TargetDirectoryId;
		directory.LastModifiedAt = DateTime.UtcNow;
		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}

internal sealed class MoveDirectoryValidator : AbstractValidator<MoveDirectory.Data>
{
	public MoveDirectoryValidator()
	{
		RuleFor(x => x.TargetDirectoryId).NotEmpty();
	}
}