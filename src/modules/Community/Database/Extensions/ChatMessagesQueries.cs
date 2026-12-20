using Community.Entities.Chats;
using Community.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class ChatMessagesQueries
{
	public static IQueryable<ChatMessage> ById(this IQueryable<ChatMessage> query, ChatMessageId messageId)
		=> query.Where(message => message.Id == messageId);

	public static IQueryable<ChatMessage> InChat(this IQueryable<ChatMessage> query, ChatId chatId)
		=> query.Where(message => message.ChatId == chatId);

	public static IQueryable<ChatMessage> SentBy(this IQueryable<ChatMessage> query, UserId userId)
		=> query.Where(message => message.SenderId == userId);

	public static IQueryable<ChatMessage> NotDeleted(this IQueryable<ChatMessage> query)
		=> query.Where(message => message.DeletedAt == null);

	public static IQueryable<ChatMessage> ByClientMessageId(this IQueryable<ChatMessage> query,
		ChatId chatId, UserId senderId, Guid clientMessageId)
		=> query.InChat(chatId).SentBy(senderId)
			.Where(message => message.ClientMessageId == clientMessageId);

	public static IQueryable<ChatMessage> Before(this IQueryable<ChatMessage> query, ChatMessageId messageId)
		=> query.Where(message => message.Id < messageId);

	public static IQueryable<ChatMessage> After(this IQueryable<ChatMessage> query, ChatMessageId messageId)
		=> query.Where(message => message.Id > messageId);

	public static IQueryable<ChatMessage> AtOrBefore(this IQueryable<ChatMessage> query, ChatMessageId messageId)
		=> query.Where(message => message.Id <= messageId);

	public static IQueryable<ChatMessage> Search(this IQueryable<ChatMessage> query, string? searchPhrase)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.NotDeleted().Where(message => EF.Functions.ContainsIgnoreCase(message.Content!, searchPhrase));
	}
}
