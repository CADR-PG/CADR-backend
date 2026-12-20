using Community.Entities.Friendships;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class FriendRequestsQueries
{
	public static IQueryable<FriendRequest> ById(this IQueryable<FriendRequest> query, Guid friendRequestId)
		=> query.Where(request => request.Id == friendRequestId);

	public static IQueryable<FriendRequest> Incoming(this IQueryable<FriendRequest> query, UserId receiverId)
		=> query.Where(request => request.ReceiverId == receiverId);

	public static IQueryable<FriendRequest> Outgoing(this IQueryable<FriendRequest> query, UserId senderId)
		=> query.Where(request => request.SenderId == senderId);

	public static IQueryable<FriendRequest> Pending(this IQueryable<FriendRequest> query)
		=> query.Where(request => request.Status == FriendRequestStatus.Pending);

	public static IQueryable<FriendRequest> SearchSender(this IQueryable<FriendRequest> query, string? searchPhrase)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(request => EF.Functions.ContainsIgnoreCase(request.SenderProfile!.Name, searchPhrase));
	}

	public static IQueryable<FriendRequest> SearchReceiver(this IQueryable<FriendRequest> query, string? searchPhrase)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(request => EF.Functions.ContainsIgnoreCase(request.ReceiverProfile!.Name, searchPhrase));
	}
}
