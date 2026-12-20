using Shared.ValueObjects;
using Users.Entities;

namespace Users.Database.Extensions;

internal static class UserSafeAccessPointsQueries
{
	public static IQueryable<UserSafeAccessPoint> ForUser(this IQueryable<UserSafeAccessPoint> query, UserId userId)
		=> query.Where(point => point.UserId == userId);

	public static IQueryable<UserSafeAccessPoint> ById(this IQueryable<UserSafeAccessPoint> query, Guid pointId)
		=> query.Where(point => point.Id == pointId);

	public static IQueryable<UserSafeAccessPoint> ByName(this IQueryable<UserSafeAccessPoint> query, string name)
		=> query.Where(point => point.Name == name);

	public static IOrderedQueryable<UserSafeAccessPoint> OrderByNewest(this IQueryable<UserSafeAccessPoint> query)
		=> query.OrderByDescending(point => point.CreatedAt);
}
