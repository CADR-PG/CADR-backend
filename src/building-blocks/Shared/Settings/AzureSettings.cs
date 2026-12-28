using System.ComponentModel.DataAnnotations;

namespace Shared.Settings;

public sealed record AzureSettings : ISettings
{
	public static string SectionName => "Azure";

	[Required]
	public required string StorageAccountConnectionString { get; init; }
}
