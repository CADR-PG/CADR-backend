using Azure.Storage.Blobs;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projects.Database;
using Projects.Database.Extensions;
using Projects.Entities;
using Projects.ReadModels;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.Extensions;

namespace Projects.Endpoints.Assets.Files;

internal readonly record struct CreateFile(
	[FromBody] CreateFile.Data Body,
	CurrentUser CurrentUser,
	[FromRoute] Guid ProjectId,
	[FromServices] ProjectsDbContext DbContext,
	[FromServices] BlobServiceClient BlobServiceClient)
{
	internal record Data(string Name, Guid DirectoryId, uint SizeInBytes);
}

internal sealed class CreateFileEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Files;
	public static string Route => "{ProjectId}/assets/files";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<AssetsFileUploadReadModel>(201)
		.AddValidation<CreateFile.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(400, "`DirectoryNotFound`")
		.ProducesError(409, "`AssetNameConflict`");

	public static async Task<IResult> Handle([AsParameters] CreateFile request, CancellationToken cancellationToken)
	{
		var (assetName, directoryId, sizeInBytes) = request.Body;
		var projectId = request.ProjectId;

		if (await request.DbContext.AssetsDirectories.OutsideProject(projectId).InDirectory(directoryId).AnyAsync(cancellationToken))
			return new ErrorResult("DirectoryNotFound", "Target directory does not exist.");

		if (await request.DbContext.AssetsFiles.InProject(projectId).InDirectory(directoryId).ByName(assetName).AnyAsync(cancellationToken))
			return new ErrorResult("AssetNameConflict", "Asset with the same name already exists in directory.", 409);

		var file = AssetsFile.Create(projectId, directoryId, assetName, sizeInBytes);

		await request.DbContext.AssetsFiles.AddAsync(file, cancellationToken);
		await request.DbContext.SaveChangesAsync(cancellationToken);

		var container = request.BlobServiceClient.GetBlobContainerClient(AssetsFile.BlobContainerName);
		var blobClient = container.GetBlobClient(file.BlobResourceName);

		var uploadSas = new Azure.Storage.Sas.BlobSasBuilder
		{
			BlobContainerName = container.Name,
			BlobName = file.BlobResourceName,
			Resource = "b",
			ExpiresOn = DateTimeOffset.UtcNow.AddMinutes(3),
		};
		uploadSas.SetPermissions(Azure.Storage.Sas.BlobSasPermissions.Write);

		var readModel = AssetsFileUploadReadModel.From(file, blobClient.GenerateSasUri(uploadSas).ForBrowser());

		return Results.Created($"projects/{projectId}/assets/files/{file.Id}", readModel);
	}
}

internal sealed class FileValidator : AbstractValidator<CreateFile.Data>
{
	public FileValidator()
	{
		RuleFor(x => x.Name).NotEmpty();
	}
}