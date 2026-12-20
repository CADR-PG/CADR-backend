using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Core.Database;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;

namespace Projects.Core.Features.Assets.Directories;

internal readonly record struct RenameDirectory(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid DirectoryId,
	[FromBody] RenameDirectory.Data Body,
	[FromServices] ProjectsDbContext DbContext)
{
	internal record Data(string Name);
}

internal sealed class RenameDirectoryEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Directories;
	public static string Route => "{ProjectId}/assets/directories/{DirectoryId}/rename";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(204)
		.AddValidation<RenameDirectory.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`ProjectAssetsDirectoryNotFound`")
		.ProducesError(409, "`DictionaryNameConflict`");

	public static async Task<IResult> Handle([AsParameters] RenameDirectory request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var directoryId = request.DirectoryId;
		var body = request.Body;

		var directory = await request.DbContext.AssetsDirectories.FirstOrDefaultAsync(af => af.ProjectId == projectId && af.Id == directoryId, cancellationToken);

		if (directory is null)
			return new ErrorResult("ProjectAssetsDirectoryNotFound", "Project assets directory not found", 404);

		if (await request.DbContext.AssetsFiles.AnyAsync(x => x.Id != directoryId && x.ProjectId == projectId && x.DirectoryId == directory.DirectoryId && x.Name == body.Name, cancellationToken))
			return new ErrorResult("DictionaryNameConflict", "Dictionary with the same name already exists.", 409);

		directory.Name = body.Name;
		directory.LastModifiedAt = DateTime.UtcNow;

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}

internal sealed class RenameDirectoryValidator : AbstractValidator<RenameDirectory.Data>
{
	public RenameDirectoryValidator()
	{
		RuleFor(x => x.Name).NotEmpty();
	}
}