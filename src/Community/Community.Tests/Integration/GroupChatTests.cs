using Community.Core.Entities.Chats;
using Community.Core.Entities.UserSettings;
using Community.Core.Features.ChatMessages;
using Community.Core.Features.ChatParticipants;
using Community.Core.Features.Chats;
using Community.Core.Features.UserSettings;
using Community.Core.Models.Chats;
using Community.Core.ValueObjects;
using Community.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shared.Services;
using Shared.ValueObjects;

namespace Community.Tests.Integration;

public sealed class GroupChatTests(PostgresFixture postgres) : IntegrationTest(postgres)
{
	[Fact]
	public async Task CreatingGroupMakesOwnerAdminAndOthersMembers()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");

		var chat = ResultAssert.Created<ChatReadModel>(
			await Host.Send(s => new CreateGroupChat(As(owner), new CreateGroupChat.Body("  Team ", [member, member, owner]), s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		Assert.Equal("Team", chat.Name);
		Assert.Equal(ChatType.Group, chat.Type);
		Assert.Equal(new Dictionary<Guid, ChatParticipantRole?> { [owner.Value] = ChatParticipantRole.Admin, [member.Value] = ChatParticipantRole.Member },
			await RolesIn(owner, chat.Id));
	}

	[Fact]
	public async Task CreatingGroupWithWhitespaceNameIsRejected()
	{
		var owner = await Host.CreateUser("Owner");

		ResultAssert.Error(await Host.Send(s => new CreateGroupChat(As(owner), new CreateGroupChat.Body("   ", null), s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)), "GroupChat.InvalidName", 400);
	}

	[Fact]
	public async Task CreatingGroupOverMemberLimitIsRejected()
	{
		var owner = await Host.CreateUser("Owner");
		var members = Enumerable.Range(0, CreateGroupChatEndpoint.MaxMembers).Select(_ => new UserId(Guid.NewGuid())).ToList();

		var result = await Host.Send(s => new CreateGroupChat(As(owner), new CreateGroupChat.Body("Big", members), s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls));

		ResultAssert.Error(result, "GroupChat.TooManyMembers", 400);
	}

	[Theory]
	[InlineData(GroupInvitePolicy.Nobody, false, false)]
	[InlineData(GroupInvitePolicy.Nobody, true, false)]
	[InlineData(GroupInvitePolicy.FriendsOnly, false, false)]
	[InlineData(GroupInvitePolicy.FriendsOnly, true, true)]
	[InlineData(GroupInvitePolicy.Everyone, false, true)]
	public async Task AddingMemberRespectsInvitePolicy(GroupInvitePolicy policy, bool areFriends, bool expectedToBeAdded)
	{
		var owner = await Host.CreateUser("Owner");
		var invitee = await Host.CreateUser("Invitee");
		if (areFriends) await MakeFriends(owner, invitee);
		ResultAssert.Ok<UserSettingsReadModel>(await Host.Send(s => new UpdateUserSettings(As(invitee), new UpdateUserSettings.Body(policy), s.DbContext)));
		var chatId = await CreateGroup(owner);

		var members = ResultAssert.Ok<Listed<ChatParticipantReadModel>>(
			await Host.Send(s => new AddGroupChatMembers(As(owner), chatId, new AddGroupChatMembers.Body([invitee]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		Assert.Equal(expectedToBeAdded, members.Items.Any(m => m.Profile.UserId == invitee.Value));
	}

	[Fact]
	public async Task CreatingGroupSkipsUsersWhoDoNotAllowInvites()
	{
		var owner = await Host.CreateUser("Owner");
		var shy = await Host.CreateUser("Shy");
		ResultAssert.Ok<UserSettingsReadModel>(await Host.Send(s => new UpdateUserSettings(As(shy), new UpdateUserSettings.Body(GroupInvitePolicy.Nobody), s.DbContext)));

		var chatId = await CreateGroup(owner, shy);

		Assert.Equal([owner.Value], (await RolesIn(owner, chatId)).Keys);
	}

	[Fact]
	public async Task BlockedUsersCannotBeAddedInEitherDirection()
	{
		var owner = await Host.CreateUser("Owner");
		var blockedByOwner = await Host.CreateUser("BlockedByOwner");
		var blockingOwner = await Host.CreateUser("BlockingOwner");
		await Block(owner, blockedByOwner);
		await Block(blockingOwner, owner);
		var chatId = await CreateGroup(owner);

		var members = ResultAssert.Ok<Listed<ChatParticipantReadModel>>(
			await Host.Send(s => new AddGroupChatMembers(As(owner), chatId, new AddGroupChatMembers.Body([blockedByOwner, blockingOwner]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		Assert.Equal([owner.Value], members.Items.Select(m => m.Profile.UserId));
	}

	[Fact]
	public async Task OnlyAdminCanAddMembers()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var newcomer = await Host.CreateUser("Newcomer");
		var chatId = await CreateGroup(owner, member);

		var result = await Host.Send(s => new AddGroupChatMembers(As(member), chatId, new AddGroupChatMembers.Body([newcomer]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls));

		ResultAssert.Error(result, "GroupChat.Forbidden", 403);
	}

	[Fact]
	public async Task AddingMembersOverLimitIsRejected()
	{
		var owner = await Host.CreateUser("Owner");
		var members = new List<UserId>();
		for (var i = 0; i < AddGroupChatMembersEndpoint.MaxMembers - 1; i++)
			members.Add(await Host.CreateUser($"Member{i}"));
		var chatId = await CreateGroup(owner, [.. members]);
		var oneTooMany = await Host.CreateUser("OneTooMany");

		var result = await Host.Send(s => new AddGroupChatMembers(As(owner), chatId, new AddGroupChatMembers.Body([oneTooMany]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls));

		ResultAssert.Error(result, "GroupChat.TooManyMembers", 400);
	}

	[Fact]
	public async Task RemovedMemberIsReactivatedWhenAddedAgain()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);
		ResultAssert.NoContent(await Host.Send(s => new RemoveGroupChatMember(As(owner), chatId, member, s.DbContext, s.TimeProvider)));
		ResultAssert.Error(
			await Host.Send(s => new SendChatMessage(As(member), chatId, new SendChatMessage.Body(Guid.NewGuid(), "hi", null), s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)),
			"Chat.NotFound", 404);
		Host.Clock.Advance(TimeSpan.FromHours(1));

		ResultAssert.Ok<Listed<ChatParticipantReadModel>>(
			await Host.Send(s => new AddGroupChatMembers(As(owner), chatId, new AddGroupChatMembers.Body([member]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		Assert.Equal(1, await Host.Query(db => db.ChatParticipants.CountAsync(p => p.ChatId == chatId && p.UserId == member)));
		var participant = await Host.Query(db => db.ChatParticipants.AsNoTracking().SingleAsync(p => p.ChatId == chatId && p.UserId == member));
		Assert.Null(participant.DeactivatedAt);
		Assert.Equal(Host.Clock.GetUtcNow(), participant.JoinedAt);
		await SendMessage(member, chatId);
	}

	[Fact]
	public async Task MemberCannotRemoveOthers()
	{
		var owner = await Host.CreateUser("Owner");
		var first = await Host.CreateUser("First");
		var second = await Host.CreateUser("Second");
		var chatId = await CreateGroup(owner, first, second);

		ResultAssert.Error(await Host.Send(s => new RemoveGroupChatMember(As(first), chatId, second, s.DbContext, s.TimeProvider)), "GroupChat.Forbidden", 403);
	}

	[Fact]
	public async Task AdminCannotBeRemovedWithoutDemotion()
	{
		var owner = await Host.CreateUser("Owner");
		var coAdmin = await Host.CreateUser("CoAdmin");
		var chatId = await CreateGroup(owner, coAdmin);
		ResultAssert.NoContent(await Host.Send(s => new PromoteGroupChatMember(As(owner), chatId, coAdmin, s.DbContext)));

		ResultAssert.Error(await Host.Send(s => new RemoveGroupChatMember(As(owner), chatId, coAdmin, s.DbContext, s.TimeProvider)), "GroupChat.CannotRemoveAdmin", 403);
	}

	[Fact]
	public async Task RemovingSelfIsRejected()
	{
		var owner = await Host.CreateUser("Owner");
		var chatId = await CreateGroup(owner);

		ResultAssert.Error(await Host.Send(s => new RemoveGroupChatMember(As(owner), chatId, owner, s.DbContext, s.TimeProvider)), "GroupChat.CannotRemoveSelf", 400);
	}

	[Fact]
	public async Task LastAdminCannotBeDemoted()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);

		ResultAssert.Error(await Host.Send(s => new DemoteGroupChatMember(As(owner), chatId, owner, s.DbContext)), "GroupChat.LastAdmin", 400);
		Assert.Equal(ChatParticipantRole.Admin, (await RolesIn(owner, chatId))[owner.Value]);
	}

	[Fact]
	public async Task AdminCanDemoteSelfWhenAnotherAdminExists()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);
		ResultAssert.NoContent(await Host.Send(s => new PromoteGroupChatMember(As(owner), chatId, member, s.DbContext)));

		ResultAssert.NoContent(await Host.Send(s => new DemoteGroupChatMember(As(owner), chatId, owner, s.DbContext)));

		var roles = await RolesIn(member, chatId);
		Assert.Equal(ChatParticipantRole.Member, roles[owner.Value]);
		Assert.Equal(ChatParticipantRole.Admin, roles[member.Value]);
	}

	[Fact]
	public async Task MemberCannotPromote()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);

		ResultAssert.Error(await Host.Send(s => new PromoteGroupChatMember(As(member), chatId, member, s.DbContext)), "GroupChat.Forbidden", 403);
	}

	[Fact]
	public async Task LeavingLastAdminPromotesLongestMember()
	{
		var owner = await Host.CreateUser("Owner");
		var early = await Host.CreateUser("Early");
		var chatId = await CreateGroup(owner, early);
		Host.Clock.Advance(TimeSpan.FromMinutes(1));
		var late = await Host.CreateUser("Late");
		ResultAssert.Ok<Listed<ChatParticipantReadModel>>(
			await Host.Send(s => new AddGroupChatMembers(As(owner), chatId, new AddGroupChatMembers.Body([late]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		ResultAssert.NoContent(await Host.Send(s => new LeaveGroupChat(As(owner), chatId, s.DbContext, s.TimeProvider)));

		var roles = await RolesIn(early, chatId);
		Assert.False(roles.ContainsKey(owner.Value));
		Assert.Equal(ChatParticipantRole.Admin, roles[early.Value]);
		Assert.Equal(ChatParticipantRole.Member, roles[late.Value]);
	}

	[Fact]
	public async Task LastMemberLeavingDeletesGroup()
	{
		var owner = await Host.CreateUser("Owner");
		var chatId = await CreateGroup(owner);

		ResultAssert.NoContent(await Host.Send(s => new LeaveGroupChat(As(owner), chatId, s.DbContext, s.TimeProvider)));

		var chat = await Host.Query(db => db.Chats.AsNoTracking().SingleAsync(c => c.Id == chatId));
		Assert.NotNull(chat.DeletedAt);
		Assert.Equal(owner, chat.DeletedBy);
	}

	[Fact]
	public async Task LeavingDirectChatIsNotPossible()
	{
		var alice = await Host.CreateUser("Alice");
		var bob = await Host.CreateUser("Bob");
		await MakeFriends(alice, bob);
		var chatId = await StartDirectChat(alice, bob);

		ResultAssert.Error(await Host.Send(s => new LeaveGroupChat(As(alice), chatId, s.DbContext, s.TimeProvider)), "GroupChat.NotFound", 404);
	}

	[Fact]
	public async Task AnyMemberCanRenameGroup()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);

		ResultAssert.NoContent(await Host.Send(s => new RenameGroupChat(As(member), chatId, new RenameGroupChat.Body("  Renamed "), s.DbContext)));

		Assert.Equal("Renamed", ResultAssert.Ok<ChatReadModel>(await Host.Send(s => new GetChatById(As(owner), chatId, s.DbContext, s.AvatarUrls))).Name);
	}

	[Fact]
	public async Task AdminCanDeleteAnyMessageButMemberOnlyOwn()
	{
		var owner = await Host.CreateUser("Owner");
		var first = await Host.CreateUser("First");
		var second = await Host.CreateUser("Second");
		var chatId = await CreateGroup(owner, first, second);
		var firstMessage = await SendMessage(first, chatId);

		ResultAssert.Error(await Host.Send(s => new DeleteChatMessage(As(second), chatId, firstMessage.Id, s.DbContext, s.TimeProvider, s.RealtimeNotifier)), "ChatMessage.Forbidden", 403);
		ResultAssert.NoContent(await Host.Send(s => new DeleteChatMessage(As(owner), chatId, firstMessage.Id, s.DbContext, s.TimeProvider, s.RealtimeNotifier)));
	}

	[Fact]
	public async Task OnlyAdminCanPinInGroup()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);
		var message = await SendMessage(member, chatId);

		ResultAssert.Error(await Host.Send(s => new PinChatMessage(As(member), chatId, message.Id, s.DbContext, s.TimeProvider, s.IdProvider, s.RealtimeNotifier)), "PinChatMessage.Forbidden", 403);
		ResultAssert.NoContent(await Host.Send(s => new PinChatMessage(As(owner), chatId, message.Id, s.DbContext, s.TimeProvider, s.IdProvider, s.RealtimeNotifier)));
	}

	[Fact]
	public async Task OnlyAdminCanDeleteGroupAndDeletedGroupDisappears()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var chatId = await CreateGroup(owner, member);

		ResultAssert.Error(await Host.Send(s => new DeleteGroupChat(As(member), chatId, s.DbContext, s.TimeProvider)), "GroupChat.Forbidden", 403);
		ResultAssert.NoContent(await Host.Send(s => new DeleteGroupChat(As(owner), chatId, s.DbContext, s.TimeProvider)));

		ResultAssert.Error(await Host.Send(s => new GetChatById(As(member), chatId, s.DbContext, s.AvatarUrls)), "Chat.NotFound", 404);
		var chats = ResultAssert.Ok<OffsetPaginated<ChatReadModel>>(await Host.Send(s => new GetPaginatedChats(As(member), null, s.DbContext, s.AvatarUrls)));
		Assert.DoesNotContain(chats.Items, chat => chat.Id == chatId);
	}

	private async Task<Dictionary<Guid, ChatParticipantRole?>> RolesIn(UserId viewer, ChatId chatId)
	{
		var participants = ResultAssert.Ok<Listed<ChatParticipantReadModel>>(await Host.Send(s => new GetChatParticipants(As(viewer), chatId, s.DbContext, s.AvatarUrls)));
		return participants.Items.ToDictionary(p => p.Profile.UserId, p => p.Role);
	}
}