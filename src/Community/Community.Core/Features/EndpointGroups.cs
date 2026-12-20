using Shared.Endpoints;

namespace Community.Core.Features;

internal static class EndpointGroups
{
	public static readonly EndpointGroup UserProfiles = new("user-profiles", "Community - User profiles");
	public static readonly EndpointGroup MyUserProfile = new("user-profile", UserProfiles.Tag);
	public static readonly EndpointGroup UserSettings = new("user-settings", "Community - User settings");
	public static readonly EndpointGroup Friends = new("friends", "Community - Friends");
	public static readonly EndpointGroup FriendRequests = new("friend-requests", "Community - Friend requests");
	public static readonly EndpointGroup UserBlocks = new("blocked-users", "Community - Blocked users");
	public static readonly EndpointGroup Chats = new("chats", "Community - Chats");
	public static readonly EndpointGroup DirectChats = new("direct-chats", Chats.Tag);
	public static readonly EndpointGroup GroupChats = new("group-chats", Chats.Tag);
	public static readonly EndpointGroup ChatParticipants = new("chats/{chatId:long}/members", "Community - Chat participants");
	public static readonly EndpointGroup GroupChatParticipants = new("group-chats", ChatParticipants.Tag);
	public static readonly EndpointGroup ChatMessages = new("chats/{chatId:long}", "Community - Chat messages");
	public static readonly EndpointGroup Realtime = new("community/events", "Community - Realtime");
}
