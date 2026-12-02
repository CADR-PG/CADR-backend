using Azure.Storage.Blobs;
using Community.Core.Avatars;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.Azurite;

namespace Community.Tests.Infrastructure;

public sealed class AzuriteFixture : IAsyncLifetime
{
	private readonly AzuriteContainer _container = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite").Build();

	/// <summary>Same service version as the module - see <c>CommunityModule.AddAvatars</c>.</summary>
	public BlobServiceClient BlobServiceClient { get; private set; } = null!;

	public async Task InitializeAsync()
	{
		await _container.StartAsync();

		BlobServiceClient = new BlobServiceClient(_container.GetConnectionString(), new BlobClientOptions(BlobClientOptions.ServiceVersion.V2025_07_05));
		await new AvatarStorage(BlobServiceClient, NullLogger<AvatarStorage>.Instance).CreateContainerIfNotExists(CancellationToken.None);
	}

	public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
