using Community.Entities.Chats;
using Community.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Shared.Database;

namespace Community.Database.Extensions;

internal static class ChatMessagePinsQueries
{
	public static IQueryable<ChatMessagePin> InChat(this IQueryable<ChatMessagePin> query, ChatId chatId)
		=> query.Where(pin => pin.ChatId == chatId);

	public static IQueryable<ChatMessagePin> ByMessageId(this IQueryable<ChatMessagePin> query, ChatMessageId messageId)
		=> query.Where(pin => pin.MessageId == messageId);

	public static IQueryable<ChatMessagePin> WithNotDeletedMessage(this IQueryable<ChatMessagePin> query)
		=> query.Where(pin => pin.Message!.DeletedAt == null);

	public static IQueryable<ChatMessagePin> Before(this IQueryable<ChatMessagePin> query,
		DateTimeOffset pinnedAt, ChatMessageId messageId)
		=> query.Where(pin => pin.PinnedAt < pinnedAt || (pin.PinnedAt == pinnedAt && pin.MessageId < messageId));

	public static IQueryable<ChatMessagePin> After(this IQueryable<ChatMessagePin> query,
		DateTimeOffset pinnedAt, ChatMessageId messageId)
		=> query.Where(pin => pin.PinnedAt > pinnedAt || (pin.PinnedAt == pinnedAt && pin.MessageId > messageId));

	public static IQueryable<ChatMessagePin> Search(this IQueryable<ChatMessagePin> query, string? searchPhrase)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(pin => EF.Functions.ContainsIgnoreCase(pin.Message!.Content!, searchPhrase));
	}
}
