using Azure.Storage.Blobs;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Hosting;
using Shared.Exceptions;
using Shared.Settings;

namespace Shared.Extensions;

public static class BlobStorageExtensions
{
	public static void AddBlobStorage(this IHostApplicationBuilder builder)
	{
		var settings = builder.Configuration.GetSettings<AzureSettings>();
		if (string.IsNullOrWhiteSpace(settings.StorageAccountConnectionString))
			throw new CadrException("`Azure:StorageAccountConnectionString` is required.");

		builder.Services.AddAzureClients(clients => clients
			.AddBlobServiceClient(settings.StorageAccountConnectionString)
			.WithVersion(BlobClientOptions.ServiceVersion.V2025_07_05));
	}
}
