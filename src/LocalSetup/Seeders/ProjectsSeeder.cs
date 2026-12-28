using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Entities;
using Shared.ValueObjects;
using System.Text.Json;

namespace LocalSetup.Seeders;

internal sealed record ProjectLocalData(
	Guid Id, UserId Owner, string Name, string Description, AssetLocalData? Scene, IReadOnlyList<AssetLocalData> Assets);

internal static class ProjectsSeeder
{
	public static async Task SeedAsync(ProjectsDbContext db, BlobServiceClient storage, ProjectLocalData project,
		CancellationToken cancellationToken)
	{
		var root = await db.AssetsDirectories.SingleOrDefaultAsync(
			directory => directory.ProjectId == project.Id && directory.DirectoryId == null, cancellationToken);
		if (root is null)
		{
			root = AssetsDirectory.CreateRoot(project.Id);
			db.AssetsDirectories.Add(root);
		}

		if (!await db.Projects.AnyAsync(p => p.Id == project.Id, cancellationToken))
		{
			db.Projects.Add(new Project
			{
				Id = project.Id,
				UserId = project.Owner,
				Name = project.Name,
				Description = project.Description,
				LastUpdate = DateTime.UtcNow,
				MainSceneFileId = project.Scene?.Id,
				EditorMetaData = project.Scene is null ? null : EditorMetadata(project.Scene, root.Id)
			});
		}

		foreach (var asset in project.Assets)
		{
			await SeedAssetAsync(db, storage, root, asset, cancellationToken);
		}

		await db.SaveChangesAsync(cancellationToken);
	}

	private static async Task SeedAssetAsync(ProjectsDbContext db, BlobServiceClient storage, AssetsDirectory root,
		AssetLocalData asset, CancellationToken cancellationToken)
	{
		var existingFile = await db.AssetsFiles.FindAsync([asset.Id], cancellationToken);
		var file = existingFile ?? new AssetsFile
		{
			Id = asset.Id,
			Name = Path.GetFileName(asset.Path),
			DirectoryId = root.Id,
			ProjectId = root.ProjectId,
			CreatedAt = DateTime.UtcNow,
			SizeInBytes = 0
		};

		// Storage can be reset independently. Restore missing blobs without rewriting existing file metadata.
		var size = await BlobStorageSeeder.EnsureAsync(
			storage, AssetsFile.BlobContainerName, file.BlobResourceName, asset, cancellationToken);
		if (existingFile is null)
		{
			file.SizeInBytes = size;
			db.AssetsFiles.Add(file);
		}
	}

	private static string EditorMetadata(AssetLocalData scene, Guid directoryId) => JsonSerializer.Serialize(new
	{
		currentScene = 0,
		scenes = new[] { new { id = scene.Id, name = Path.GetFileName(scene.Path), directoryId } },
		game = scene.Id
	});
}