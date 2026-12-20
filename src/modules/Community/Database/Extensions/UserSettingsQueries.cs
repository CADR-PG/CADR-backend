using Community.Entities.UserSettings;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class UserSettingsQueries
{
	public static IQueryable<UserSettings> ByUserId(this IQueryable<UserSettings> query, UserId userId)
		=> query.Where(settings => settings.UserId == userId);
}
