using Community.Core.Features.Realtime;
using Community.Core.Realtime;
using Microsoft.Extensions.Options;
using Shared.Endpoints.Requests;
using Shared.ValueObjects;
using System.Net.ServerSentEvents;

namespace Community.Tests.Unit;

public sealed class RealtimeConnectionRegistryTests
{
	private readonly RealtimeConnectionRegistry _registry = new();
	private readonly UserId _alice = new(Guid.NewGuid());
	private readonly UserId _bob = new(Guid.NewGuid());

	private static RealtimeNotification Notification(params UserId[] recipientIds)
		=> new(Guid.NewGuid(), recipientIds, "test.event", """{"value":1}""");

	private static List<SseItem<string>> Drain(RealtimeConnection connection)
	{
		var items = new List<SseItem<string>>();
		while (connection.Reader.TryRead(out var item)) items.Add(item);
		return items;
	}

	[Fact]
	public void HandlerIgnoresNotificationWhenNoRecipientIsConnectedToThisInstance()
	{
		var bob = _registry.Connect(_bob, bufferCapacity: 10);

		RealtimeNotificationHandler.Handle(Notification(_alice), _registry);

		Assert.Empty(Drain(bob));
		Assert.False(_registry.IsConnected(_alice));
	}

	[Fact]
	public void HandlerDeliversNotificationToConnectedRecipients()
	{
		var alice = _registry.Connect(_alice, bufferCapacity: 10);
		var notification = Notification(_alice);

		RealtimeNotificationHandler.Handle(notification, _registry);

		var item = Assert.Single(Drain(alice));
		Assert.Equal("test.event", item.EventType);
		Assert.Equal("""{"value":1}""", item.Data);
		Assert.Equal(notification.Id.ToString("N"), item.EventId);
	}

	[Fact]
	public void NotificationIsDeliveredOnlyToConnectedRecipientsOnEveryTheirConnectionOnce()
	{
		var aliceTab = _registry.Connect(_alice, bufferCapacity: 10);
		var alicePhone = _registry.Connect(_alice, bufferCapacity: 10);
		var bob = _registry.Connect(_bob, bufferCapacity: 10);

		_registry.Dispatch(Notification(_alice, _alice, new UserId(Guid.NewGuid())));

		Assert.Single(Drain(aliceTab));
		Assert.Single(Drain(alicePhone));
		Assert.Empty(Drain(bob));
	}

	[Fact]
	public void DisconnectedConnectionNoLongerReceivesNotifications()
	{
		var first = _registry.Connect(_alice, bufferCapacity: 10);
		var second = _registry.Connect(_alice, bufferCapacity: 10);

		_registry.Disconnect(first);
		_registry.Dispatch(Notification(_alice));

		Assert.Empty(Drain(first));
		Assert.Single(Drain(second));
		Assert.True(_registry.IsConnected(_alice));

		_registry.Disconnect(second);

		Assert.False(_registry.IsConnected(_alice));
	}

	[Fact]
	public async Task ConcurrentConnectsAndDisconnectsKeepRegistryConsistent()
	{
		await Parallel.ForAsync(0, 1000, (_, _) =>
		{
			_registry.Disconnect(_registry.Connect(_alice, bufferCapacity: 1));
			return ValueTask.CompletedTask;
		});

		Assert.False(_registry.IsConnected(_alice));
	}

	[Fact]
	public void ConnectionWithFullBufferIsCompletedInsteadOfLosingEvents()
	{
		var connection = _registry.Connect(_alice, bufferCapacity: 2);

		_registry.Dispatch(Notification(_alice));
		_registry.Dispatch(Notification(_alice));
		_registry.Dispatch(Notification(_alice));

		Assert.Equal(2, Drain(connection).Count);
		Assert.True(connection.Reader.Completion.IsCompleted);
	}

	[Fact]
	public void CompleteAllEndsCurrentAndNewConnections()
	{
		var before = _registry.Connect(_alice, bufferCapacity: 10);

		_registry.CompleteAll();
		var after = _registry.Connect(_bob, bufferCapacity: 10);

		Assert.True(before.Reader.Completion.IsCompleted);
		Assert.True(after.Reader.Completion.IsCompleted);
	}

	[Fact]
	public void BroadcastWritesToAllConnections()
	{
		var alice = _registry.Connect(_alice, bufferCapacity: 10);
		var bob = _registry.Connect(_bob, bufferCapacity: 10);

		_registry.Broadcast(new SseItem<string>(string.Empty, RealtimeEvents.Heartbeat));

		Assert.Equal(RealtimeEvents.Heartbeat, Assert.Single(Drain(alice)).EventType);
		Assert.Equal(RealtimeEvents.Heartbeat, Assert.Single(Drain(bob)).EventType);
	}
}

public sealed class SubscribeToEventsTests
{
	private readonly RealtimeConnectionRegistry _registry = new();
	private readonly UserId _alice = new(Guid.NewGuid());

	private SubscribeToEvents CreateRequest() => new(new CurrentUser(_alice), _registry, Options.Create(new RealtimeSettings()));

	[Fact]
	public async Task StreamStartsWithReadyThenDeliversNotificationsAndUnregistersWhenClientDisconnects()
	{
		using var disconnect = new CancellationTokenSource();
		await using var stream = SubscribeToEventsEndpoint.Stream(CreateRequest(), disconnect.Token).GetAsyncEnumerator();

		Assert.False(_registry.IsConnected(_alice)); // registered when the response starts
		Assert.True(await stream.MoveNextAsync());
		Assert.Equal(RealtimeEvents.Ready, stream.Current.EventType);
		Assert.True(_registry.IsConnected(_alice));

		_registry.Dispatch(new RealtimeNotification(Guid.NewGuid(), [_alice], RealtimeEvents.ChatMessageCreated, "{}"));
		Assert.True(await stream.MoveNextAsync());
		Assert.Equal(RealtimeEvents.ChatMessageCreated, stream.Current.EventType);

		var next = stream.MoveNextAsync();
		await disconnect.CancelAsync();

		Assert.False(await next);
		Assert.False(_registry.IsConnected(_alice));
	}

	[Fact]
	public async Task StreamEndsWhenApplicationStops()
	{
		await using var stream = SubscribeToEventsEndpoint.Stream(CreateRequest(), CancellationToken.None).GetAsyncEnumerator();
		Assert.True(await stream.MoveNextAsync());

		_registry.CompleteAll();

		Assert.False(await stream.MoveNextAsync());
		Assert.False(_registry.IsConnected(_alice));
	}

	[Fact]
	public async Task HandleReturnsServerSentEventsResult()
	{
		var result = await SubscribeToEventsEndpoint.Handle(CreateRequest(), CancellationToken.None);

		Assert.Equal("ServerSentEventsResult`1", result.GetType().Name);
	}
}

public sealed class RealtimeSettingsTests
{
	[Fact]
	public void SubscriptionNameIsUniquePerInstanceByDefault()
	{
		var first = new RealtimeSettings().SubscriptionName;
		var second = new RealtimeSettings().SubscriptionName;

		Assert.NotEqual(first, second);
		Assert.StartsWith("api-realtime-", first, StringComparison.Ordinal);
		Assert.True(first.Length <= 50, "Azure Service Bus subscription names are limited to 50 characters.");
	}

	[Fact]
	public void SubscriptionNameUsesConfiguredInstanceId()
		=> Assert.Equal("api-realtime-instance-a", new RealtimeSettings { InstanceId = "instance-a" }.SubscriptionName);
}