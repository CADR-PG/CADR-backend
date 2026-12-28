using Shared.Settings;
using System.ComponentModel.DataAnnotations;

namespace Users.Settings;

public class GoogleClientSettings : ISettings
{
	public static string SectionName => "Users:OAuthProviders:Google";

	[Required]
	public required string ClientId { get; set; }
	[Required]
	public required string ClientSecret { get; set; }
}