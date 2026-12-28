using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Projects.Entities;
using Projects.ReadModels;
using Shared.Endpoints;
using Shared.Endpoints.Results;
using Shared.Extensions;

namespace Projects.Endpoints.Assets.Files;

internal readonly record struct RequestFileDownload(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid FileId,
	[FromServices] ProjectsDbContext DbContext,
	[FromServices] BlobServiceClient BlobServiceClient);

internal sealed class RequestFileDownloadEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Files;
	public static string Route => "{ProjectId}/assets/files/{FileId}/request-download";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<AssetsFileDownloadReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`ProjectAssetsFileNotFound`");

	public static async Task<IResult> Handle([AsParameters] RequestFileDownload request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var fileId = request.FileId;

		var file = await request.DbContext.AssetsFiles.InProject(projectId).ById(fileId).FirstOrDefaultAsync(cancellationToken);

		if (file is null)
			return new ErrorResult("ProjectAssetsFileNotFound", "Project assets file does not exists", 404);

		var container = request.BlobServiceClient.GetBlobContainerClient(AssetsFile.BlobContainerName);
		var blobClient = container.GetBlobClient(file.BlobResourceName);

		var expiresOn = DateTimeOffset.UtcNow.AddHours(12);

		var downloadSasBuilder = new BlobSasBuilder
		{
			BlobName = file.BlobResourceName,
			Resource = "b",
			ExpiresOn = expiresOn,
		};
		downloadSasBuilder.SetPermissions(BlobSasPermissions.Read);

		var readModel = AssetsFileDownloadReadModel.From(file, blobClient.GenerateSasUri(downloadSasBuilder).ForBrowser());

		return Results.Ok(readModel);
	}
}