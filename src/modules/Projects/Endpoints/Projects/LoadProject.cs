using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Projects.ReadModels;
using Shared.Endpoints;
using System.Text.Json;

namespace Projects.Endpoints.Projects;

internal readonly record struct LoadProject(
	[FromRoute] Guid ProjectId,
	[FromServices] ProjectsDbContext DbContext);

internal sealed class LoadProjectEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Projects;
	public static string Route => "load-project/{ProjectId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization();

	public static async Task<IResult> Handle([AsParameters] LoadProject request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var project = await request.DbContext.Projects.ById(projectId).FirstAsync(cancellationToken);
		var sceneString = project.EditorMetaData;

		if (string.IsNullOrEmpty(sceneString))
			return Results.BadRequest();

		// PRM zawiera project.Id, project.Name, project.Description, project.MainSceneFileId,
		//		project.EditorMetaData, project.LastUpdate
		var projectReadModel = ProjectReadModel.From(project);

		return Results.Ok(projectReadModel);
	}
}