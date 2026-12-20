using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.UserSettings;
using Community.Core.Features.UserProfiles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using UserSettingsEntity = Community.Core.Entities.UserSettings.UserSettings;

namespace Community.Core.Features.UserSettings;

internal sealed class UserSettingsReadModel
{
	public required GroupInvitePolicy GroupInvitePolicy { get; init; }

	public static UserSettingsReadModel Default { get; } = new() { GroupInvitePolicy = GroupInvitePolicy.Everyone };

	public static readonly Expression<Func<UserSettingsEntity, UserSettingsReadModel>> MappingExpression =
		settings => new UserSettingsReadModel { GroupInvitePolicy = settings.GroupInvitePolicy };
}

internal readonly record struct GetUserSettings(
	CurrentUser CurrentUser,
	[FromServices] CommunityDbContext DbContext
);

internal readonly record struct UpdateUserSettings(
	CurrentUser CurrentUser,
	UpdateUserSettings.Body Payload,
	[FromServices] CommunityDbContext DbContext
)
{
	internal sealed record Body([property: Required][property: EnumDataType(typeof(GroupInvitePolicy))] GroupInvitePolicy? GroupInvitePolicy);
}

internal sealed class GetUserSettingsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.UserSettings;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<UserSettingsReadModel>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`UserProfile.NotFound`");

	public static async Task<IResult> Handle([AsParameters] GetUserSettings request, CancellationToken cancellationToken)
	{
		var dbContext = request.DbContext;

		// Settings belong to the user profile (FK with cascade delete) - no profile, no settings.
		if (!await dbContext.UserProfiles.AnyAsync(profile => profile.UserId == request.CurrentUser.Id, cancellationToken))
			return UserProfileErrors.NotFound();

		var readModel = await dbContext.UserSettings
			.AsNoTracking()
			.Where(settings => settings.UserId == request.CurrentUser.Id)
			.Select(UserSettingsReadModel.MappingExpression)
			.FirstOrDefaultAsync(cancellationToken);

		return Results.Ok(readModel ?? UserSettingsReadModel.Default);
	}
}

internal sealed class UpdateUserSettingsEndpoint : IPutEndpoint
{
	public static EndpointGroup Group => EndpointGroups.UserSettings;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<UpdateUserSettings.Body>()
		.Produces<UserSettingsReadModel>()
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`UserProfile.NotFound`");

	public static async Task<IResult> Handle([AsParameters] UpdateUserSettings request, CancellationToken cancellationToken)
	{
		var (currentUser, payload, dbContext) = request;

		// Settings belong to the user profile (FK with cascade delete) - no profile, no settings.
		if (!await dbContext.UserProfiles.AnyAsync(profile => profile.UserId == currentUser.Id, cancellationToken))
			return UserProfileErrors.NotFound();

		var settings = await dbContext.UserSettings
			.FirstOrDefaultAsync(x => x.UserId == currentUser.Id, cancellationToken);

		if (settings is null)
		{
			settings = new UserSettingsEntity { UserId = currentUser.Id };
			dbContext.UserSettings.Add(settings);
		}

		settings.GroupInvitePolicy = payload.GroupInvitePolicy!.Value;

		try
		{
			await dbContext.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
		{
			// The profile was deleted concurrently.
			return UserProfileErrors.NotFound();
		}
		catch (DbUpdateException exception) when (exception.IsUniqueViolation())
		{
			dbContext.ChangeTracker.Clear();
			await dbContext.UserSettings
				.Where(x => x.UserId == currentUser.Id)
				.ExecuteUpdateAsync(setters => setters.SetProperty(x => x.GroupInvitePolicy, payload.GroupInvitePolicy!.Value), cancellationToken);
		}

		return Results.Ok(new UserSettingsReadModel { GroupInvitePolicy = payload.GroupInvitePolicy!.Value });
	}
}
