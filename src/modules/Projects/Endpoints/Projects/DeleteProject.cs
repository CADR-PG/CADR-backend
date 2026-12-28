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

internal readonly record struct DeleteProject(
	[FromRoute] Guid ProjectId,
	[FromServices] ProjectsDbContext DbContext)
{

}

internal sealed class DeleteProjectEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Projects;
	public static string Route => "delete-project/{ProjectId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization().AddValidation<DeleteProject>();

	public static async Task<IResult> Handle([AsParameters] DeleteProject request, CancellationToken cancellationToken)
	{
		var project = await request.DbContext.Projects.ById(request.ProjectId).FirstOrDefaultAsync(cancellationToken);

		if (project == null)
			return Results.NotFound();

		request.DbContext.Remove(project);

		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}

internal sealed class DeleteProjectValidator : AbstractValidator<DeleteProject>
{
	public DeleteProjectValidator()
	{
		RuleFor(p => p.ProjectId).NotEmpty();
	}
}