using Shared.Endpoints;

namespace Community.Core.Features.FriendRequests;

internal static class EndpointGroups
{
	public static readonly EndpointGroup FriendRequests = new("friend-requests", "Community - Friend requests");
}
