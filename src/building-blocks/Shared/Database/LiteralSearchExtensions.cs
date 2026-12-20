using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using System.Linq.Expressions;

namespace Shared.Database;

public static class LiteralSearchExtensions
{
	/// <summary>Matches a literal substring using PostgreSQL ILIKE, trimming and limiting the phrase to 100 characters.</summary>
	public static bool ContainsIgnoreCase(this DbFunctions _, string value, string searchPhrase)
		=> throw new InvalidOperationException("ContainsIgnoreCase requires an EF Core query with UseLiteralSearch enabled.");

	public static DbContextOptionsBuilder UseLiteralSearch(this DbContextOptionsBuilder options)
		=> options.AddInterceptors(LiteralSearchInterceptor.Instance);

	private sealed class LiteralSearchInterceptor : ExpressionVisitor, IQueryExpressionInterceptor
	{
		public static readonly LiteralSearchInterceptor Instance = new();

		// PostgreSQL substring returns the available text even when the phrase is shorter than the limit.
		private static readonly Expression<Func<DbFunctions, string, string, bool>> Match = (functions, value, phrase) =>
			functions.ILike(value, "%" + phrase.Trim().Substring(0, 100)
				.Replace("\\", "\\\\")
				.Replace("%", "\\%")
				.Replace("_", "\\_") + "%", "\\");

		public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
			=> Visit(queryExpression);

		protected override Expression VisitMethodCall(MethodCallExpression node)
		{
			if (node.Method.DeclaringType != typeof(LiteralSearchExtensions) || node.Method.Name != nameof(ContainsIgnoreCase))
				return base.VisitMethodCall(node);

			return ReplacingExpressionVisitor.Replace(Match.Parameters, Visit(node.Arguments), Match.Body);
		}
	}
}
