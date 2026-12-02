using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.UserProfiles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Core.Features.UserProfiles;

/// <param name="File">Optional for binding only - a missing file is rejected by the handler with an error body (binding fails with an empty one).</param>
internal record struct ChangeMyUserProfileAvatar(
	CurrentUser CurrentUser,
	[property: FromForm(Name = "file")] IFormFile? File
) : IHttpRequest;

internal record struct RemoveMyUserProfileAvatar(CurrentUser CurrentUser) : IHttpRequest;

internal sealed class ChangeMyUserProfileAvatarEndpoint : IEndpoint
{
	/// <summary>The file and the multipart overhead - larger requests are rejected before the file is read.</summary>
	private const long MaxRequestSize = AvatarImage.MaxFileSize + 64 * 1024;

	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPut<ChangeMyUserProfileAvatar, ChangeMyUserProfileAvatarHandler>("user-profile/avatar")
		.WithDescription($"""
			Uploads a JPEG, PNG or WebP image (multipart/form-data field `file`, at most 5 MB and {AvatarImage.MaxSourceDimension} × {AvatarImage.MaxSourceDimension} px)
			as the avatar - its center square is stored as a {AvatarImage.Size} × {AvatarImage.Size} px WebP image without metadata.
			The avatar can be changed at most {UserProfile.MaxAvatarChangesPerDay} times a day.
			""")
		.WithMetadata(new RequestSizeLimitAttribute(MaxRequestSize))
		// the PUT method requires a CORS preflight, so the request cannot be forged by a cross-site HTML form
		.DisableAntiforgery()
		.Produces<MyUserProfileReadModel>()
		.RequireAuthorization()
		.ProducesError(400, "`UserProfile.InvalidAvatar`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`UserProfile.NotFound`")
		.ProducesError(413, "`UserProfile.AvatarTooLarge`")
		.ProducesError(429, "`UserProfile.AvatarChangeLimitReached`");
}

internal sealed class RemoveMyUserProfileAvatarEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapDelete<RemoveMyUserProfileAvatar, RemoveMyUserProfileAvatarHandler>("user-profile/avatar")
		.Produces<MyUserProfileReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`UserProfile.NotFound`");
}

internal sealed class ChangeMyUserProfileAvatarHandler(
	CommunityDbContext dbContext,
	AvatarStorage avatarStorage,
	AvatarUrls avatarUrls,
	TimeProvider timeProvider
) : IHttpRequestHandler<ChangeMyUserProfileAvatar>
{
	public async Task<IResult> Handle(ChangeMyUserProfileAvatar request, CancellationToken cancellationToken)
	{
		var (currentUser, file) = request;

		if (file is null)
			return new ErrorResult("UserProfile.InvalidAvatar", "Avatar file (form field `file`) is required.");

		if (file.Length > AvatarImage.MaxFileSize)
			return new ErrorResult("UserProfile.AvatarTooLarge", "Avatar file must be at most 5 MB.", 413);

		BinaryData? image;
		string? error;
		await using (var stream = file.OpenReadStream())
			(image, error) = AvatarImage.Convert(stream);

		if (image is null)
			return new ErrorResult("UserProfile.InvalidAvatar", error ?? "Invalid avatar image.");

		await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
		await dbContext.LockUserProfileForUpdate(currentUser.Id, cancellationToken);

		var profile = await dbContext.UserProfiles
			.FirstOrDefaultAsync(userProfile => userProfile.UserId == currentUser.Id, cancellationToken);

		if (profile is null)
			return UserProfileErrors.NotFound();

		var now = timeProvider.GetUtcNow();

		if (profile.GetAvatarChangesToday(now) >= UserProfile.MaxAvatarChangesPerDay)
			return UserProfileErrors.LimitReached("UserProfile.AvatarChangeLimitReached",
				$"Avatar can be changed at most {UserProfile.MaxAvatarChangesPerDay} times a day.", now);

		// the blob is overwritten before the commit - if the commit fails, the profile keeps the previous URL version
		// (served with the new image) and the change is not counted
		profile.ChangeAvatar(now);
		await avatarStorage.Upload(currentUser.Id, image, cancellationToken);
		await dbContext.SaveChangesAsync(cancellationToken);
		await transaction.CommitAsync(cancellationToken);

		var editsToday = await dbContext.CountEditsToday(currentUser.Id, now, cancellationToken);
		return Results.Ok(MyUserProfileReadModel.Map(profile, avatarUrls.Get(profile), editsToday, now));
	}
}

internal sealed class RemoveMyUserProfileAvatarHandler(
	CommunityDbContext dbContext,
	AvatarStorage avatarStorage,
	AvatarUrls avatarUrls,
	TimeProvider timeProvider
) : IHttpRequestHandler<RemoveMyUserProfileAvatar>
{
	public async Task<IResult> Handle(RemoveMyUserProfileAvatar request, CancellationToken cancellationToken)
	{
		var currentUserId = request.CurrentUser.Id;

		await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
		await dbContext.LockUserProfileForUpdate(currentUserId, cancellationToken);

		var profile = await dbContext.UserProfiles
			.FirstOrDefaultAsync(userProfile => userProfile.UserId == currentUserId, cancellationToken);

		if (profile is null)
			return UserProfileErrors.NotFound();

		var hadAvatar = profile.HasAvatar;
		if (hadAvatar)
		{
			profile.RemoveAvatar();
			await dbContext.SaveChangesAsync(cancellationToken);
		}

		await transaction.CommitAsync(cancellationToken);

		if (hadAvatar)
			await avatarStorage.TryDelete(currentUserId);

		var now = timeProvider.GetUtcNow();
		var editsToday = await dbContext.CountEditsToday(currentUserId, now, cancellationToken);
		return Results.Ok(MyUserProfileReadModel.Map(profile, avatarUrls.Get(profile), editsToday, now));
	}
}
