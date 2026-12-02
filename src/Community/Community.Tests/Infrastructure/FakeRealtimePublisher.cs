using Community.Core.Realtime;
using Shared.ValueObjects;
using System.Collections.Concurrent;

namespace Community.Tests.Infrastructure;

internal sealed record PublishedRealtimeNotification(IReadOnlyList<UserId> RecipientIds, string Event, object? Payload);

/// <summary>Records real-time notifications instead of publishing them to the message broker.</summary>
internal sealed class FakeRealtimePublisher : IRealtimePublisher
{
	private readonly ConcurrentQueue<PublishedRealtimeNotification> _published = new();

	public IReadOnlyList<PublishedRealtimeNotification> Published => [.. _published];

	public IReadOnlyList<PublishedRealtimeNotification> OfEvent(string eventName)
		=> [.. _published.Where(notification => notification.Event == eventName)];

	/// <summary>The only notification of the event - fails when there is none or more.</summary>
	public (IReadOnlyList<UserId> RecipientIds, TPayload Payload) Single<TPayload>(string eventName)
	{
		var notification = Assert.Single(OfEvent(eventName));
		return (notification.RecipientIds, Assert.IsType<TPayload>(notification.Payload));
	}

	public void Clear() => _published.Clear();

	public Task Publish<TPayload>(IReadOnlyCollection<UserId> recipientIds, string eventName, TPayload payload)
	{
		_published.Enqueue(new PublishedRealtimeNotification([.. recipientIds], eventName, payload));
		return Task.CompletedTask;
	}
}