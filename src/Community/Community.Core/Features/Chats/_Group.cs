using Shared.Endpoints;

namespace Community.Core.Features.Chats;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Chats = new("chats", "Community - Chats");
	public static readonly EndpointGroup DirectChats = new("direct-chats", Chats.Tag);
	public static readonly EndpointGroup GroupChats = new("group-chats", Chats.Tag);
}
