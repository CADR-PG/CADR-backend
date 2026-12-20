using Shared.Endpoints;

namespace Community.Core.Features.Friends;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Friends = new("friends", "Community - Friends");
}
