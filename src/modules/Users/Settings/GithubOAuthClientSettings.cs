using Shared.Settings;
using System.ComponentModel.DataAnnotations;

namespace Users.Settings;

public class GithubOAuthClientSettings : ISettings
{
	public static string SectionName => "Users:OAuthProviders:GitHub";

	[Required]
	public required string ClientId { get; set; }
	[Required]
	public required string ClientSecret { get; set; }
}