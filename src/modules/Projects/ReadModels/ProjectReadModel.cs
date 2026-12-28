using Projects.Entities;

namespace Projects.ReadModels;

internal record ProjectReadModel(Guid Id, string? Name, string? Description, Guid? MainSceneFileId, string? MetaData, DateTime LastUpdate)
{
	public static ProjectReadModel From(Project project) =>
		new(project.Id, project.Name, project.Description, project.MainSceneFileId, project.EditorMetaData, project.LastUpdate);
}