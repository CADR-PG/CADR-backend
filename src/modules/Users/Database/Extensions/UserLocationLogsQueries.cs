using Shared.ValueObjects;
using Users.Clients.IpApi;
using Users.Entities;

namespace Users.Database.Extensions;

internal static class UserLocationLogsQueries
{
	public static IQueryable<UserLocationLog> ForUser(this IQueryable<UserLocationLog> query, UserId userId)
		=> query.Where(log => log.UserId == userId);

	public static IQueryable<UserLocationLog> WithoutFallbackIpAddress(this IQueryable<UserLocationLog> query)
		=> query.Where(log => log.IpAddress != IpApiDefaults.FallbackIpAddress);

	public static IOrderedQueryable<UserLocationLog> OrderByNewest(this IQueryable<UserLocationLog> query)
		=> query.OrderByDescending(log => log.OccuredAt);
}
