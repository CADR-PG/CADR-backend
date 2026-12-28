using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Projects.Database;
using Projects.Database.Extensions;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Services;

namespace Projects.Endpoints.Projects;

internal readonly record struct GetAllUserProjects(
	CurrentUser CurrentUser,
	[FromServices] ProjectsDbContext DbContext);

internal sealed class GetAllUserProjectsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Projects;
	public static string Route => "projects";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization();

	public static async Task<IResult> Handle([AsParameters] GetAllUserProjects request, CancellationToken cancellationToken)
	{
		var projects = request.DbContext.Projects.ForUser(request.CurrentUser.Id);
		var paginatedProjects = await OffsetPaginated.Create(projects, cancellationToken: cancellationToken);
		return Results.Ok(paginatedProjects);
	}
}