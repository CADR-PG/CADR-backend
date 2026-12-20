using Shared.Endpoints;

namespace Community.Core.Features.ChatParticipants;

internal static class EndpointGroups
{
	public static readonly EndpointGroup ChatParticipants = new("chats/{chatId:long}/members", "Community - Chat participants");
	public static readonly EndpointGroup GroupChatParticipants = new("group-chats", ChatParticipants.Tag);
}
