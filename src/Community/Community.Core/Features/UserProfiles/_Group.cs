using Shared.Endpoints;

namespace Community.Core.Features.UserProfiles;

internal static class EndpointGroups
{
	public static readonly EndpointGroup UserProfiles = new("user-profiles", "Community - User profiles");
	public static readonly EndpointGroup MyUserProfile = new("user-profile", UserProfiles.Tag);
}
