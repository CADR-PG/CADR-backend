using Community.Avatars;
using Community.Entities.UserBlocks;
using Community.Models.Profiles;
using System.Linq.Expressions;

namespace Community.Models.Friendships;

internal sealed record BlockedUserReadModel
{
	public required UserProfileSummaryReadModel Profile { get; init; }
	public required DateTimeOffset BlockedAt { get; init; }

	public static Expression<Func<UserBlock, BlockedUserReadModel>> GetMappingExpression(AvatarUrls avatarUrls) =>
		friendRequest =>
			new BlockedUserReadModel
			{
				Profile = new UserProfileSummaryReadModel
				{
					UserId = friendRequest.BlockedId,
					Name = friendRequest.BlockedProfile!.Name,
					AvatarUrl = AvatarUrls.Get(avatarUrls.Container, friendRequest.BlockedId, friendRequest.BlockedProfile!.HasAvatar, friendRequest.BlockedProfile!.AvatarChangedAt)
				},
				BlockedAt = friendRequest.BlockedAt
			};

}