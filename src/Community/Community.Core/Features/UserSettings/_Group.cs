using Shared.Endpoints;

namespace Community.Core.Features.UserSettings;

internal static class EndpointGroups
{
	public static readonly EndpointGroup UserSettings = new("user-settings", "Community - User settings");
}
