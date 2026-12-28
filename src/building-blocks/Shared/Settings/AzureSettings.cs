namespace Shared.Settings;

public sealed record AzureSettings : ISettings
{
	public static string SectionName => "Azure";

	public required string StorageAccountConnectionString { get; init; }
}
