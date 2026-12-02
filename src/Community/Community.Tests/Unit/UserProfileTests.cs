using Community.Core.Database.Configurations;
using Community.Core.Entities.UserProfiles;
using Shared.ValueObjects;

namespace Community.Tests.Unit;

public sealed class UserProfileTests
{
	[Theory]
	[InlineData("alice.smith@example.com", "alice.smith")]
	[InlineData("  bob@example.com ", "bob")]
	[InlineData("no-at-sign", "no-at-sign")]
	[InlineData("@example.com", "@example.com")]
	[InlineData("   ", "user")]
	public void DefaultNameIsEmailLocalPart(string email, string expected)
		=> Assert.Equal(expected, UserProfile.GetDefaultName(email));

	[Fact]
	public void DefaultNameIsTruncated()
		=> Assert.Equal(UserProfileConfiguration.MaxNameLength,
			UserProfile.GetDefaultName($"{new string('a', UserProfileConfiguration.MaxNameLength + 1)}@example.com").Length);

	[Fact]
	public void CreatedProfileHasNoFirstAndLastNameAndIsNotCustomized()
	{
		var profile = UserProfile.Create(new UserId(Guid.NewGuid()), "alice@example.com");

		Assert.Null(profile.FirstName);
		Assert.Null(profile.LastName);
		Assert.Equal("alice", profile.Name);
		Assert.False(profile.IsNameCustomized);
	}

	[Fact]
	public void AvatarChangesAreCountedPerUtcDayOfTheLastChange()
	{
		var profile = UserProfile.Create(new UserId(Guid.NewGuid()), "alice@example.com");
		var morning = new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero);

		Assert.False(profile.HasAvatar);
		Assert.Equal(0, profile.GetAvatarChangesToday(morning));

		profile.ChangeAvatar(morning);
		profile.ChangeAvatar(morning.AddHours(15));

		Assert.True(profile.HasAvatar);
		Assert.Equal(morning.AddHours(15), profile.AvatarChangedAt);
		Assert.Equal(2, profile.GetAvatarChangesToday(morning.AddHours(15)));

		profile.RemoveAvatar();
		Assert.False(profile.HasAvatar);
		Assert.Equal(2, profile.GetAvatarChangesToday(morning.AddHours(15)));

		var nextDay = morning.AddHours(16);
		Assert.Equal(0, profile.GetAvatarChangesToday(nextDay));
		profile.ChangeAvatar(nextDay);
		Assert.Equal(1, profile.GetAvatarChangesToday(nextDay));
	}
}
