using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Core.Database;
using Projects.Core.ReadModels;
using Shared.Endpoints;
using Shared.Endpoints.Validation;

namespace Projects.Core.Features.Projects;

internal readonly record struct ModifyProject(
	[FromRoute] Guid ProjectId,
	[FromBody] ModifyProject.Data Body,
	[FromServices] ProjectsDbContext DbContext)
{
	internal sealed record Data(string Name, string Description);
}

internal sealed class ModifyProjectEndpoint : IPutEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Projects;
	public static string Route => "modify-project/{ProjectId}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization().AddValidation<ModifyProject.Data>();

	public static async Task<IResult> Handle([AsParameters] ModifyProject request, CancellationToken cancellationToken)
	{
		var (name, description) = request.Body;
		var project = await request.DbContext.Projects.Where(p => p.Id == request.ProjectId).FirstOrDefaultAsync(cancellationToken);
		if (project == null)
			return Results.NotFound();

		project.Name = name;
		project.Description = description;
		project.LastUpdate = DateTime.UtcNow;

		await request.DbContext.SaveChangesAsync(cancellationToken);
		var readModel = ProjectReadModel.From(project);

		return Results.Ok(readModel);
	}
}

internal sealed class ModifyProjectValidator : AbstractValidator<ModifyProject.Data>
{
	public ModifyProjectValidator()
	{
		RuleFor(x => x.Name).NotEmpty();
	}
}