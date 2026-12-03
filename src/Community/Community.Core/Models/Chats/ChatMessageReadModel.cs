using Community.Core.Avatars;
using Community.Core.Entities.Chats;
using Community.Core.Models.Profiles;
using Community.Core.ValueObjects;
using Shared.ValueObjects;
using System.Linq.Expressions;

namespace Community.Core.Models.Chats;

internal sealed class ChatMessageReadModel
{
	public required ChatMessageId Id { get; set; }
	public required ChatMessageType Type { get; set; }
	public required ChatMessageEventType? EventType { get; set; }
	public required string? Content { get; set; }
	public required UserId SenderId { get; set; }
	/// <summary>Sender profile - display name is the sender's chat nickname or, when not set, the profile name.</summary>
	public required UserProfileSummaryReadModel Sender { get; set; }
	public required DateTimeOffset SentAt { get; set; }
	public required DateTimeOffset? EditedAt { get; set; }
	public required DateTimeOffset? DeletedAt { get; set; }

	public required ReferencedMessageReadModel? ReferencedMessage { get; set; }

	internal sealed class ReferencedMessageReadModel
	{
		public required ChatMessageId Id { get; init; }
		public ChatMessageType Type { get; init; }
		public required UserId SenderId { get; init; }
		public required string? Content { get; init; }
	}

	public static Expression<Func<ChatMessage, ChatMessageReadModel>> GetMappingExpression(AvatarUrls avatarUrls) => chatMessage => new ChatMessageReadModel
	{
		Id = chatMessage.Id,
		Type = chatMessage.Type,
		EventType = chatMessage.EventType,
		Content = chatMessage.DeletedAt == null ? chatMessage.Content : null,
		SenderId = chatMessage.SenderId,
		Sender = new UserProfileSummaryReadModel
		{
			UserId = chatMessage.SenderId,
			Name = chatMessage.Sender!.Name ?? chatMessage.Sender.UserProfile!.Name,
			AvatarUrl = AvatarUrls.Get(avatarUrls.Container, chatMessage.SenderId, chatMessage.Sender.UserProfile!.HasAvatar, chatMessage.Sender.UserProfile!.AvatarChangedAt)
		},
		SentAt = chatMessage.SentAt,
		EditedAt = chatMessage.EditedAt,
		DeletedAt = chatMessage.DeletedAt,
		ReferencedMessage = chatMessage.ReferencedMessageId == null ? null : new ReferencedMessageReadModel
		{
			Id = chatMessage.ReferencedMessage!.Id,
			Type = chatMessage.ReferencedMessage.Type,
			SenderId = chatMessage.ReferencedMessage.SenderId,
			Content = chatMessage.ReferencedMessage.DeletedAt == null ? chatMessage.ReferencedMessage.Content : null
		}
	};

}