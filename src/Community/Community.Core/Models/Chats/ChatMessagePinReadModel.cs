using Community.Core.Avatars;
using Community.Core.Entities.Chats;
using Community.Core.Models.Profiles;
using Shared.ValueObjects;
using System.Linq.Expressions;

namespace Community.Core.Models.Chats;

internal sealed class ChatMessagePinReadModel
{
	public required UserId PinnedBy { get; set; }
	public required DateTimeOffset PinnedAt { get; set; }
	public required ChatMessageReadModel Message { get; set; }

	public static Expression<Func<ChatMessagePin, ChatMessagePinReadModel>> GetMappingExpression(AvatarUrls avatarUrls) => chatMessagePin => new ChatMessagePinReadModel
	{
		PinnedBy = chatMessagePin.PinnedById,
		PinnedAt = chatMessagePin.PinnedAt,
		Message = new ChatMessageReadModel
		{
			Id = chatMessagePin.Message!.Id,
			Type = chatMessagePin.Message.Type,
			EventType = chatMessagePin.Message.EventType,
			Content = chatMessagePin.Message.DeletedAt == null ? chatMessagePin.Message.Content : null,
			SenderId = chatMessagePin.Message.SenderId,
			Sender = new UserProfileSummaryReadModel
			{
				UserId = chatMessagePin.Message.SenderId,
				Name = chatMessagePin.Message.Sender!.Name ?? chatMessagePin.Message.Sender.UserProfile!.Name,
				AvatarUrl = AvatarUrls.Get(avatarUrls.Container, chatMessagePin.Message.SenderId, chatMessagePin.Message.Sender.UserProfile!.HasAvatar, chatMessagePin.Message.Sender.UserProfile!.AvatarChangedAt)
			},
			SentAt = chatMessagePin.Message.SentAt,
			EditedAt = chatMessagePin.Message.EditedAt,
			DeletedAt = chatMessagePin.Message.DeletedAt,
			ReferencedMessage = chatMessagePin.Message.ReferencedMessageId == null ? null : new ChatMessageReadModel.ReferencedMessageReadModel
			{
				Id = chatMessagePin.Message.ReferencedMessage!.Id,
				Type = chatMessagePin.Message.ReferencedMessage.Type,
				SenderId = chatMessagePin.Message.ReferencedMessage.SenderId,
				Content = chatMessagePin.Message.ReferencedMessage.DeletedAt == null ? chatMessagePin.Message.ReferencedMessage.Content : null
			}
		}
	};

}