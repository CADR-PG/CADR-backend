using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace LocalSetup.Seeders;

/// <summary>Source files shared by a project and its immutable published snapshot.</summary>
internal sealed record AssetLocalData(Guid Id, string Path, string ContentType);

internal static class BlobStorageSeeder
{
	public static async Task ConfigureCorsAsync(BlobServiceClient client, CancellationToken cancellationToken)
	{
		const string origins = "http://localhost:5173,https://localhost:5173";
		var properties = (await client.GetPropertiesAsync(cancellationToken)).Value;
		if (properties.Cors.Any(rule => rule.AllowedOrigins == origins))
		{
			return;
		}

		properties.Cors.Add(new BlobCorsRule
		{
			AllowedOrigins = origins,
			AllowedMethods = "GET,HEAD,PUT,OPTIONS",
			AllowedHeaders = "*",
			ExposedHeaders = "*",
			MaxAgeInSeconds = 600
		});
		await client.SetPropertiesAsync(properties, cancellationToken);
	}

	/// <summary>Uploads the fixture only if the blob is missing and returns the blob size in bytes.</summary>
	public static async Task<uint> EnsureAsync(BlobServiceClient storage, string container, string blobName,
		AssetLocalData asset, CancellationToken cancellationToken)
	{
		var blob = storage.GetBlobContainerClient(container).GetBlobClient(blobName);
		try
		{
			var properties = await blob.GetPropertiesAsync(cancellationToken: cancellationToken);
			return checked((uint)properties.Value.ContentLength);
		}
		catch (RequestFailedException ex) when (ex.ErrorCode == "BlobNotFound" || ex.Status == 404)
		{
			var fixturePath = Path.Combine(AppContext.BaseDirectory, "Data", "Blobs", asset.Path);
			await using var file = File.OpenRead(fixturePath);
			await blob.UploadAsync(file, new BlobUploadOptions
			{
				Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
				HttpHeaders = new BlobHttpHeaders { ContentType = asset.ContentType }
			}, cancellationToken);
			return checked((uint)file.Length);
		}
	}
}