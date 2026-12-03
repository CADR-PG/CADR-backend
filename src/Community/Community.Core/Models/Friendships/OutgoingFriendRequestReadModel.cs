using Community.Core.Avatars;
using Community.Core.Entities.Friendships;
using Community.Core.Entities.UserProfiles;
using Community.Core.Models.Profiles;
using System.Linq.Expressions;

namespace Community.Core.Models.Friendships;

internal enum OutgoingFriendRequestStatus
{
	Sent,
	Accepted
}

internal sealed record OutgoingFriendRequestReadModel
{
	public required Guid? Id { get; init; }
	public required OutgoingFriendRequestStatus Status { get; init; }
	public required DateTimeOffset? SentAt { get; init; }
	public required UserProfileSummaryReadModel Profile { get; init; }

	public static OutgoingFriendRequestReadModel Accepted(UserProfile receiverProfile, AvatarUrls avatarUrls) => new()
	{
		Id = null,
		Status = OutgoingFriendRequestStatus.Accepted,
		SentAt = null,
		Profile = UserProfileSummaryReadModel.Map(receiverProfile, avatarUrls)
	};

	public static OutgoingFriendRequestReadModel Sent(FriendRequest friendRequest, UserProfile receiverProfile, AvatarUrls avatarUrls) => new()
	{
		Id = friendRequest.Id,
		Status = OutgoingFriendRequestStatus.Sent,
		SentAt = friendRequest.SentAt,
		Profile = UserProfileSummaryReadModel.Map(receiverProfile, avatarUrls)
	};

	public static Expression<Func<FriendRequest, OutgoingFriendRequestReadModel>> GetMappingExpression(AvatarUrls avatarUrls) => friendRequest =>
		new OutgoingFriendRequestReadModel
		{
			Id = friendRequest.Id,
			Status = OutgoingFriendRequestStatus.Sent,
			SentAt = friendRequest.SentAt,
			Profile = new UserProfileSummaryReadModel
			{
				UserId = friendRequest.ReceiverId,
				Name = friendRequest.ReceiverProfile!.Name,
				AvatarUrl = AvatarUrls.Get(avatarUrls.Container, friendRequest.ReceiverId, friendRequest.ReceiverProfile!.HasAvatar, friendRequest.ReceiverProfile!.AvatarChangedAt)
			}
		};
}