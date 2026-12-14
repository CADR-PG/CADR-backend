using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Shop.Core.Database.Extensions;

internal static class DatabaseExtensions
{
	public static bool IsUniqueViolation(this DbUpdateException exception)
		=> exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}