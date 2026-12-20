using Shared.Endpoints;

namespace Community.Core.Features.ChatMessages;

internal static class EndpointGroups
{
	public static readonly EndpointGroup ChatMessages = new("chats/{chatId:long}", "Community - Chat messages");
}
