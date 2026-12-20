using Shared.ValueObjects;
using Users.Entities;

namespace Users.Database.Extensions;

internal static class UsersQueries
{
	public static IQueryable<User> ById(this IQueryable<User> query, UserId userId)
		=> query.Where(user => user.Id == userId);

	public static IQueryable<User> ByIds(this IQueryable<User> query, IReadOnlyCollection<UserId> userIds)
		=> query.Where(user => userIds.Contains(user.Id));

	public static IQueryable<User> ByEmail(this IQueryable<User> query, string email)
		=> query.Where(user => user.Email == email);

	public static IQueryable<User> WithPasswordResetToken(this IQueryable<User> query, Guid token)
		=> query.Where(user => user.PasswordResetToken == token);

	public static IQueryable<User> After(this IQueryable<User> query, UserId userId)
		=> query.Where(user => user.Id > userId);

	public static IOrderedQueryable<User> OrderById(this IQueryable<User> query)
		=> query.OrderBy(user => user.Id);
}
