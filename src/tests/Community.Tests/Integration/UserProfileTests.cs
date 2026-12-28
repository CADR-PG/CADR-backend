using Community.Endpoints.UserProfiles;
using Community.Models.Profiles;
using Community.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.Services;

namespace Community.Tests.Integration;

public sealed class UserProfileTests(PostgresFixture postgres) : IntegrationTest(postgres)
{
	[Fact]
	public async Task UnchangedEditDoesNotCountTowardsDailyLimit()
	{
		var userId = await Host.CreateUser("Alice", "Smith");

		var profile = ResultAssert.Ok<MyUserProfileReadModel>(
			await Host.Send(s => new UpdateMyUserProfile(As(userId), new UpdateMyUserProfile.Body("Alice.Smith", null), s.DbContext, s.TimeProvider, s.AvatarUrls)));

		Assert.Equal(UserProfileLimit, profile.EditLimit.RemainingEdits);
		Assert.Equal(0, await Host.Query(db => db.UserProfileEdits.CountAsync(edit => edit.UserId == userId)));
	}

	[Fact]
	public async Task EditsAreLimitedPerUtcDayAndResetAtMidnight()
	{
		var userId = await Host.CreateUser("Alice");
		for (var edit = 1; edit <= UserProfileLimit; edit++)
		{
			var profile = ResultAssert.Ok<MyUserProfileReadModel>(
				await Host.Send(s => new UpdateMyUserProfile(As(userId), new UpdateMyUserProfile.Body($"Name {edit}", $"note {edit}"), s.DbContext, s.TimeProvider, s.AvatarUrls)));
			Assert.Equal(UserProfileLimit - edit, profile.EditLimit.RemainingEdits);
		}

		var limited = await Host.Send(s => new UpdateMyUserProfile(As(userId), new UpdateMyUserProfile.Body("One too many", null), s.DbContext, s.TimeProvider, s.AvatarUrls));
		ResultAssert.Error(limited, "UserProfile.EditLimitReached", 429);

		var nextMidnight = new DateTimeOffset(Host.Clock.GetUtcNow().UtcDateTime.Date.AddDays(1), TimeSpan.Zero);
		Host.Clock.SetUtcNow(nextMidnight);

		var afterReset = ResultAssert.Ok<MyUserProfileReadModel>(
			await Host.Send(s => new UpdateMyUserProfile(As(userId), new UpdateMyUserProfile.Body("Next day", null), s.DbContext, s.TimeProvider, s.AvatarUrls)));
		Assert.Equal("Next day", afterReset.Name);
		Assert.Equal(UserProfileLimit - 1, afterReset.EditLimit.RemainingEdits);
		Assert.Equal(nextMidnight.AddDays(1), afterReset.EditLimit.ResetsAt);
	}

	[Fact]
	public async Task SearchExcludesSelfAndUsersBlockedInEitherDirection()
	{
		var marker = Guid.NewGuid().ToString("N")[..10];
		var me = await Host.CreateUser("Me", marker);
		var visible = await Host.CreateUser("Visible", marker);
		var blockedByMe = await Host.CreateUser("BlockedByMe", marker);
		var blockingMe = await Host.CreateUser("BlockingMe", marker);
		await Block(me, blockedByMe);
		await Block(blockingMe, me);

		var page = ResultAssert.Ok<OffsetPaginated<UserProfileSummaryReadModel>>(
			await Host.Send(s => new GetPaginatedUserProfiles(As(me), marker, s.DbContext, s.AvatarUrls)));

		Assert.Equal([visible.Value], page.Items.Select(item => item.UserId));
	}

	[Theory]
	[InlineData("%")]
	[InlineData("_")]
	public async Task SearchTreatsLikeWildcardsLiterally(string wildcard)
	{
		var me = await Host.CreateUser("Me");
		await Host.CreateUser("Plain", "Name");

		var page = ResultAssert.Ok<OffsetPaginated<UserProfileSummaryReadModel>>(
			await Host.Send(s => new GetPaginatedUserProfiles(As(me), wildcard, s.DbContext, s.AvatarUrls)));

		Assert.Empty(page.Items);
	}

	[Theory]
	[InlineData("abc", "AbC", true)]
	[InlineData("100%", "100%", true)]
	[InlineData("100%", "1000", false)]
	[InlineData("a_b", "a_b", true)]
	[InlineData("a_b", "axb", false)]
	[InlineData(@"c:\dir", @"C:\Dir", true)]
	[InlineData(@"\%", @"\%", true)]
	[InlineData(@"\%", @"\other", false)]
	[InlineData(@"  a_b%\  ", @"A_B%\", true)]
	public async Task ContainsIgnoreCaseMatchesLiteralSubstrings(string phrase, string text, bool expected)
	{
		var userId = await Host.CreateUser("LiteralSearch");
		var matches = await Host.Query(db => db.UserProfiles
			.Where(profile => profile.UserId == userId)
			.Select(profile => EF.Functions.ContainsIgnoreCase(profile.Name + text + "!", phrase))
			.SingleAsync());

		Assert.Equal(expected, matches);
	}

	[Theory]
	[InlineData("_", "_", true)]
	[InlineData("_extra", "_", true)]
	[InlineData("_extra", "x", false)]
	public async Task ContainsIgnoreCaseTrimsThenLimitsTo100CharactersBeforeEscaping(string suffix, string ending, bool expected)
	{
		var userId = await Host.CreateUser("LiteralSearch");
		var prefix = new string('x', 99);
		var phrase = $"  {prefix}{suffix}  ";
		var matches = await Host.Query(db => db.UserProfiles
			.AnyAsync(profile => profile.UserId == userId && EF.Functions.ContainsIgnoreCase(profile.Name + prefix + ending, phrase)));

		Assert.Equal(expected, matches);
	}

	private const int UserProfileLimit = Entities.UserProfiles.UserProfile.MaxEditsPerDay;
}