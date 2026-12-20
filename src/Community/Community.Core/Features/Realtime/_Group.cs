using Shared.Endpoints;

namespace Community.Core.Features.Realtime;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Realtime = new("community/events", "Community - Realtime");
}
