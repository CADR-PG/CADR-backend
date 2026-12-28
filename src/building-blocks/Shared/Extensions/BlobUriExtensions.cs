namespace Shared.Extensions;

public static class BlobUriExtensions
{
	/// <summary>Compose exposes Azurite on the same port on the host. Keep the signed path and query intact.</summary>
	public static Uri ForBrowser(this Uri blobUri)
		=> blobUri.Host == "cadr.azurite" ? new UriBuilder(blobUri) { Host = "localhost" }.Uri : blobUri;
}