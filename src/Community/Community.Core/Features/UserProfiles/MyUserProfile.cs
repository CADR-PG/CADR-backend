using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Configurations;
using Community.Core.Database.Extensions;
using Community.Core.Entities.UserProfiles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shared.ValueObjects;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Community.Core.Features.UserProfiles;

internal sealed class MyUserProfileReadModel
{
	public required UserId UserId { get; init; }

	public required string? FirstName { get; init; }

	public required string? LastName { get; init; }

	public required string Name { get; init; }
	public required string? Note { get; init; }

	/// <summary>Public URL of the avatar image (512 × 512 WebP), <c>null</c> when the user has no avatar.</summary>
	public required Uri? AvatarUrl { get; init; }

	/// <summary>Daily limit of name and note changes.</summary>
	public required EditLimitReadModel EditLimit { get; init; }

	/// <summary>Daily limit of avatar uploads (removing the avatar is not limited).</summary>
	public required EditLimitReadModel AvatarChangeLimit { get; init; }

	internal sealed class EditLimitReadModel
	{
		public required int MaxEditsPerDay { get; init; }
		public required int RemainingEdits { get; init; }

		public required DateTimeOffset ResetsAt { get; init; }

		public static EditLimitReadModel Create(int maxEditsPerDay, int editsToday, DateTimeOffset now) => new()
		{
			MaxEditsPerDay = maxEditsPerDay,
			RemainingEdits = Math.Max(maxEditsPerDay - editsToday, 0),
			ResetsAt = UserProfile.GetDayStart(now).AddDays(1)
		};
	}

	public static MyUserProfileReadModel Map(UserProfile profile, Uri? avatarUrl, int editsToday, DateTimeOffset now) => new()
	{
		UserId = profile.UserId,
		FirstName = profile.FirstName,
		LastName = profile.LastName,
		Name = profile.Name,
		Note = profile.Note,
		AvatarUrl = avatarUrl,
		EditLimit = EditLimitReadModel.Create(UserProfile.MaxEditsPerDay, editsToday, now),
		AvatarChangeLimit = EditLimitReadModel.Create(UserProfile.MaxAvatarChangesPerDay, profile.GetAvatarChangesToday(now), now)
	};
}

internal static class UserProfileEditsQueries
{
	public static Task<int> CountEditsToday(this CommunityDbContext dbContext, UserId userId, DateTimeOffset now, CancellationToken cancellationToken)
	{
		var dayStart = UserProfile.GetDayStart(now);

		return dbContext.UserProfileEdits
			.CountAsync(edit => edit.UserId == userId && edit.EditedAt >= dayStart, cancellationToken);
	}
}

internal readonly record struct GetMyUserProfile(
	CurrentUser CurrentUser,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider,
	[FromServices] AvatarUrls AvatarUrls
);

internal readonly record struct UpdateMyUserProfile(
	CurrentUser CurrentUser,
	UpdateMyUserProfile.Body Payload,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider,
	[FromServices] AvatarUrls AvatarUrls
)
{
	internal sealed record Body(
		[property: Required][property: MaxLength(UserProfileConfiguration.MaxNameLength)] string Name,
		[property: MaxLength(UserProfileConfiguration.MaxNoteLength)] string? Note
	);
}

internal sealed class GetMyUserProfileEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.MyUserProfile;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<MyUserProfileReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`UserProfile.NotFound`");

	public static async Task<IResult> Handle([AsParameters] GetMyUserProfile request, CancellationToken cancellationToken)
	{
		var dbContext = request.DbContext;
		var timeProvider = request.TimeProvider;
		var avatarUrls = request.AvatarUrls;

		var currentUserId = request.CurrentUser.Id;

		var profile = await dbContext.UserProfiles
			.AsNoTracking()
			.FirstOrDefaultAsync(userProfile => userProfile.UserId == currentUserId, cancellationToken);

		if (profile is null)
			return UserProfileErrors.NotFound();

		var now = timeProvider.GetUtcNow();
		var editsToday = await dbContext.CountEditsToday(currentUserId, now, cancellationToken);

		return Results.Ok(MyUserProfileReadModel.Map(profile, avatarUrls.Get(profile), editsToday, now));
	}
}

internal sealed class UpdateMyUserProfileEndpoint : IPutEndpoint
{
	public static EndpointGroup Group => EndpointGroups.MyUserProfile;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<UpdateMyUserProfile.Body>()
		.Produces<MyUserProfileReadModel>()
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`, `UserProfile.InvalidName`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`UserProfile.NotFound`")
		.ProducesError(429, "`UserProfile.EditLimitReached`");

	public static async Task<IResult> Handle([AsParameters] UpdateMyUserProfile request, CancellationToken cancellationToken)
	{
		var (currentUser, payload, dbContext, timeProvider, avatarUrls) = request;

		var name = payload.Name.Trim();
		if (name.Length == 0)
			return new ErrorResult("UserProfile.InvalidName",
				$"Name must be between 1 and {UserProfileConfiguration.MaxNameLength} characters.");

		var note = string.IsNullOrWhiteSpace(payload.Note) ? null : payload.Note.Trim();

		await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
		await dbContext.LockUserProfileForUpdate(currentUser.Id, cancellationToken);

		var profile = await dbContext.UserProfiles
			.FirstOrDefaultAsync(userProfile => userProfile.UserId == currentUser.Id, cancellationToken);

		if (profile is null)
			return UserProfileErrors.NotFound();

		var now = timeProvider.GetUtcNow();
		var editsToday = await dbContext.CountEditsToday(currentUser.Id, now, cancellationToken);

		var isChanged = profile.Name != name || profile.Note != note;

		if (isChanged && editsToday >= UserProfile.MaxEditsPerDay)
			return UserProfileErrors.LimitReached("UserProfile.EditLimitReached",
				$"Profile can be edited at most {UserProfile.MaxEditsPerDay} times a day.", now);

		if (profile.Edit(name, note, timeProvider) is not null)
		{
			editsToday++;
			await dbContext.SaveChangesAsync(cancellationToken);
		}

		await transaction.CommitAsync(cancellationToken);

		return Results.Ok(MyUserProfileReadModel.Map(profile, avatarUrls.Get(profile), editsToday, now));
	}
}

internal static class UserProfileErrors
{
	public static ErrorResult NotFound()
		=> new("UserProfile.NotFound", "User profile does not exist.", 404);

	public static ErrorResult LimitReached(string type, string message, DateTimeOffset now)
		=> new(type, message, 429)
		{
			Details = [new ErrorResultDetail("resetsAt", [UserProfile.GetDayStart(now).AddDays(1).ToString("O", CultureInfo.InvariantCulture)])]
		};
}
