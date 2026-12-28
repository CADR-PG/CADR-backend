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

internal readonly record struct RequestFileUpload(
	[FromRoute] Guid ProjectId,
	[FromRoute] Guid FileId,
	[FromServices] ProjectsDbContext DbContext,
	[FromServices] BlobServiceClient BlobServiceClient);

internal sealed class RequestUploadEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Files;
	public static string Route => "{ProjectId}/assets/files/{FileId}/move";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<AssetsFileUploadReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`Unauthorized`")
		.ProducesError(404, "`ProjectAssetsFileNotFound`");

	public static async Task<IResult> Handle([AsParameters] RequestFileUpload request, CancellationToken cancellationToken)
	{
		var projectId = request.ProjectId;
		var fileId = request.FileId;

		var file = await request.DbContext.AssetsFiles.InProject(projectId).ById(fileId).FirstOrDefaultAsync(cancellationToken);

		if (file is null)
			return new ErrorResult("ProjectAssetsFileNotFound", "Project assets file does not exists", 404);

		var container = request.BlobServiceClient.GetBlobContainerClient(AssetsFile.BlobContainerName);
		var blobClient = container.GetBlobClient(file.BlobResourceName);

		var expiresOn = DateTimeOffset.UtcNow.AddMinutes(3);

		var downloadSasBuilder = new BlobSasBuilder
		{
			BlobName = file.BlobResourceName,
			Resource = "b",
			ExpiresOn = expiresOn,
		};
		downloadSasBuilder.SetPermissions(BlobSasPermissions.Write);

		var readModel = AssetsFileDownloadReadModel.From(file, blobClient.GenerateSasUri(downloadSasBuilder).ForBrowser());

		return Results.Ok(readModel);
	}
}