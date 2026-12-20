using Shared.Endpoints;

namespace Community.Core.Features.UserBlocks;

internal static class EndpointGroups
{
	public static readonly EndpointGroup UserBlocks = new("blocked-users", "Community - Blocked users");
}
