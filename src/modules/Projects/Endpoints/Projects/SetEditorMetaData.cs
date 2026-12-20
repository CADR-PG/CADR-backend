using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Shared.Endpoints;
using Shared.Endpoints.Validation;

namespace Projects.Endpoints.Projects;

internal readonly record struct SetEditorMetaData(
	[FromRoute] Guid ProjectId,
	[FromBody] SetEditorMetaData.Data Body,
	[FromServices] ProjectsDbContext DbContext)
{
	internal record Data(object Scene, Guid MainSceneFileId);
}

internal sealed class SetEditorMetaDataEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Projects;
	public static string Route => "save-meta-data/{ProjectId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization().AddValidation<SetEditorMetaData>();

	public static async Task<IResult> Handle([AsParameters] SetEditorMetaData request, CancellationToken cancellationToken)
	{
		var project = await request.DbContext.Projects.ById(request.ProjectId).FirstOrDefaultAsync(cancellationToken);

		if (project == null)
			return Results.NotFound();

		var scene = request.Body.Scene;

		project.EditorMetaData = scene.ToString();
		project.LastUpdate = DateTime.UtcNow;

		var mainSceneId = request.Body.MainSceneFileId;

		if (project.MainSceneFileId is null || project.MainSceneFileId == Guid.Empty && mainSceneId != Guid.Empty)
			project.MainSceneFileId = mainSceneId;

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}

internal sealed class SetEditorMetaDataValidator : AbstractValidator<SetEditorMetaData>
{
	public SetEditorMetaDataValidator()
	{
		RuleFor(p => p.ProjectId).NotEmpty();
		RuleFor(p => p.Body.Scene).NotEmpty();
	}
}