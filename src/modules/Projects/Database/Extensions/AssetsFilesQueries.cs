using Projects.Entities;

namespace Projects.Database.Extensions;

internal static class AssetsFilesQueries
{
	public static IQueryable<AssetsFile> InProject(this IQueryable<AssetsFile> query, Guid projectId)
		=> query.Where(file => file.ProjectId == projectId);

	public static IQueryable<AssetsFile> ById(this IQueryable<AssetsFile> query, Guid fileId)
		=> query.Where(file => file.Id == fileId);

	public static IQueryable<AssetsFile> ExcludingId(this IQueryable<AssetsFile> query, Guid assetId)
		=> query.Where(file => file.Id != assetId);

	public static IQueryable<AssetsFile> InDirectory(this IQueryable<AssetsFile> query, Guid? directoryId)
		=> query.Where(file => file.DirectoryId == directoryId);

	public static IQueryable<AssetsFile> ByName(this IQueryable<AssetsFile> query, string name)
		=> query.Where(file => file.Name == name);
}
