using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Settings;

namespace Shared.Extensions;

public static class BlobStorageExtensions
{
	public static void AddBlobStorage(this IHostApplicationBuilder builder)
	{
		var settings = builder.Configuration.GetSettings<AzureSettings>();

		builder.Services.AddAzureClients(clients => clients
			.AddBlobServiceClient(settings.StorageAccountConnectionString)
			.WithVersion(BlobClientOptions.ServiceVersion.V2025_07_05));
	}

	public static Task CreateBlobContainerIfNotExistsAsync(this IServiceProvider services, string name,
		CancellationToken cancellationToken, PublicAccessType access = PublicAccessType.None)
		=> services.GetRequiredService<BlobServiceClient>().GetBlobContainerClient(name)
			.CreateIfNotExistsAsync(access, cancellationToken: cancellationToken);
}
