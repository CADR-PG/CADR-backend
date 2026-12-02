using Community.Core.Avatars;
using Community.Core.Entities.Friendships;
using Community.Core.Entities.UserProfiles;
using Community.Core.Models.Profiles;
using Shared.ValueObjects;
using System.Linq.Expressions;

namespace Community.Core.Models.Friendships;

internal sealed class FriendReadModel
{
	public required UserProfileSummaryReadModel Profile { get; set; }
	public required DateTimeOffset FriendshipStartedAt { get; set; }

	public static Expression<Func<Friendship, FriendReadModel>> GetMappingExpression(UserId currentUserId, AvatarUrls avatarUrls) =>
		connection => new FriendReadModel
		{
			Profile = connection.LowerUserId == currentUserId
				? new UserProfileSummaryReadModel
				{
					UserId = connection.HigherUserId,
					Name = connection.HigherUser!.Name,
					AvatarUrl = AvatarUrls.Get(avatarUrls.Container, connection.HigherUserId, connection.HigherUser!.HasAvatar, connection.HigherUser!.AvatarChangedAt)
				}
				: new UserProfileSummaryReadModel
				{
					UserId = connection.LowerUserId,
					Name = connection.LowerUser!.Name,
					AvatarUrl = AvatarUrls.Get(avatarUrls.Container, connection.LowerUserId, connection.LowerUser!.HasAvatar, connection.LowerUser!.AvatarChangedAt)
				},
			FriendshipStartedAt = connection.StartedAt
		};

	public static FriendReadModel Map(UserProfile profile, DateTimeOffset startedAt, AvatarUrls avatarUrls) =>
		new()
		{
			Profile = UserProfileSummaryReadModel.Map(profile, avatarUrls),
			FriendshipStartedAt = startedAt
		};
}