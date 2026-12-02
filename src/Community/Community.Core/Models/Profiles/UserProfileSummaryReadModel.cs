using Community.Core.Avatars;
using Community.Core.Entities.UserProfiles;
using System.Linq.Expressions;

namespace Community.Core.Models.Profiles;

internal sealed class UserProfileSummaryReadModel
{
	public required Guid UserId { get; set; }
	public required string Name { get; set; }

	/// <summary>Public URL of the avatar image (512 × 512 WebP), <c>null</c> when the user has no avatar.</summary>
	public required Uri? AvatarUrl { get; set; }

	public static Expression<Func<UserProfile, UserProfileSummaryReadModel>> GetMappingExpression(AvatarUrls avatarUrls) => userProfile =>
		new UserProfileSummaryReadModel
		{
			UserId = userProfile.UserId,
			Name = userProfile.Name,
			AvatarUrl = AvatarUrls.Get(avatarUrls.Container, userProfile.UserId, userProfile.HasAvatar, userProfile.AvatarChangedAt)
		};

	public static UserProfileSummaryReadModel Map(UserProfile profile, AvatarUrls avatarUrls) => new()
	{
		UserId = profile.UserId,
		Name = profile.Name,
		AvatarUrl = avatarUrls.Get(profile)
	};
}