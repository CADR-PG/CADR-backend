using Projects.Entities;
using Shared.ValueObjects;

namespace Projects.Database.Extensions;

internal static class ProjectsQueries
{
	public static IQueryable<Project> ById(this IQueryable<Project> query, Guid projectId)
		=> query.Where(project => project.Id == projectId);

	public static IQueryable<Project> ForUser(this IQueryable<Project> query, UserId userId)
		=> query.Where(project => project.UserId == userId);

	public static IQueryable<Project> WithNameAndDescription(this IQueryable<Project> query, string? name, string? description)
		=> query.Where(project => project.Name == name && project.Description == description);
}
