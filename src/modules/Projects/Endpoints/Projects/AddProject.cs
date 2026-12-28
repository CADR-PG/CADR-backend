using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Projects.Entities;
using Projects.ReadModels;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;

namespace Projects.Endpoints.Projects;


internal readonly record struct AddProject(
	[FromBody] AddProject.Data Body,
	CurrentUser CurrentUser,
	[FromServices] ProjectsDbContext DbContext)
{
	internal record Data(string Name, string Description);
}

internal sealed class AddProjectEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Projects;
	public static string Route => "add-project";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddValidation<AddProject.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] AddProject request, CancellationToken cancellationToken)
	{
		var (name, description) = request.Body;
		var currentUser = request.CurrentUser;
		var exists = await request.DbContext.Projects
			.ForUser(currentUser.Id)
			.WithNameAndDescription(name, description)
			.AnyAsync(cancellationToken);
		if (exists)
			return Errors.ProjectWithThisNameAlreadyExists;
		var project = new Project
		{
			Id = Guid.NewGuid(),
			Name = name,
			Description = description,
			LastUpdate = DateTime.UtcNow,
			UserId = currentUser.Id,
		};

		await request.DbContext.Projects.AddAsync(project, cancellationToken);
		// TODO: temp
		await request.DbContext.AssetsDirectories.AddAsync(AssetsDirectory.CreateRoot(project.Id), cancellationToken);
		//temp
		await request.DbContext.SaveChangesAsync(cancellationToken);

		var readModel = ProjectReadModel.From(project);

		return Results.Ok(readModel);
	}
}

internal sealed class ProjectValidator : AbstractValidator<AddProject.Data>
{
	public ProjectValidator()
	{
		RuleFor(x => x.Name).NotEmpty();
	}
}