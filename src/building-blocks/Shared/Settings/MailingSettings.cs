using System.ComponentModel.DataAnnotations;

namespace Shared.Settings;

public sealed record MailingSettings : ISettings
{
	public static string SectionName => "Shared:Mailing";

	[Required]
	public required string SmtpHost { get; init; }
	[Range(1, 65535)]
	public required int SmtpPort { get; init; }
	[Required]
	public required string SmtpPassword { get; init; }
	[Required]
	public required string SmtpEmail { get; init; }
	[Required]
	public required string SenderName { get; init; }
}