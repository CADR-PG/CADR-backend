using System.ComponentModel.DataAnnotations;

namespace Shared.Settings;

public sealed record PostgreSqlSettings([property: Required] string ConnectionString) : ISettings
{
	public static string SectionName => "PostgreSql";
}