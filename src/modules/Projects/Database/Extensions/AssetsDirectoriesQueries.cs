using Projects.Entities;

namespace Projects.Database.Extensions;

internal static class AssetsDirectoriesQueries
{
	public static IQueryable<AssetsDirectory> InProject(this IQueryable<AssetsDirectory> query, Guid projectId)
		=> query.Where(directory => directory.ProjectId == projectId);

	public static IQueryable<AssetsDirectory> ById(this IQueryable<AssetsDirectory> query, Guid directoryId)
		=> query.Where(directory => directory.Id == directoryId);

	public static IQueryable<AssetsDirectory> OutsideProject(this IQueryable<AssetsDirectory> query, Guid projectId)
		=> query.Where(directory => directory.ProjectId != projectId);

	public static IQueryable<AssetsDirectory> InDirectory(this IQueryable<AssetsDirectory> query, Guid? parentDirectoryId)
		=> query.Where(directory => directory.DirectoryId == parentDirectoryId);
}
