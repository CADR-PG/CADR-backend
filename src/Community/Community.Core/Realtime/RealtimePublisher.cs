using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Shared.ValueObjects;
using System.Text.Json;
using Wolverine;

namespace Community.Core.Realtime;

internal interface IRealtimePublisher
{
	Task Publish<TPayload>(IReadOnlyCollection<UserId> recipientIds, string eventName, TPayload payload);
}

/// <remarks>
/// Without the transactional outbox: the sending endpoint is buffered in memory (<see cref="CommunityModule.ConfigureRealtime" />),
/// so nothing is written to the message store and the request does not wait for Azure Service Bus.
/// </remarks>
internal sealed class RealtimePublisher(
	IMessageBus messageBus,
	IOptions<JsonOptions> jsonOptions,
	IOptions<RealtimeSettings> settings
) : IRealtimePublisher
{
	public async Task Publish<TPayload>(IReadOnlyCollection<UserId> recipientIds, string eventName, TPayload payload)
	{
		if (recipientIds.Count == 0) return;

		// the same serializer options as the HTTP responses - payloads are the same read models
		var data = JsonSerializer.Serialize(payload, jsonOptions.Value.SerializerOptions);

		await messageBus.PublishAsync(
			new RealtimeNotification(Guid.CreateVersion7(), [.. recipientIds], eventName, data),
			new DeliveryOptions { DeliverWithin = settings.Value.MessageTimeToLive });
	}
}