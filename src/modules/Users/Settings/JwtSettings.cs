using Shared.Settings;
using System.ComponentModel.DataAnnotations;

namespace Users.Settings;

public class JwtSettings : ISettings
{
	public static string SectionName => "Users:JsonWebTokens";

	[Required]
	public required string AccessSecret { get; set; }
	[PositiveDuration]
	public required TimeSpan AccessLifetime { get; set; }
	[Required]
	public required string RefreshSecret { get; set; }
	[PositiveDuration]
	public required TimeSpan RefreshLifetime { get; set; }
	[Required]
	public required string Issuer { get; set; }
	[Required]
	public required string Audience { get; set; }
}