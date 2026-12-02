using Shared.ValueObjects;
using Wolverine.Attributes;

namespace Community.Core.Realtime;

/// <summary>
/// Real-time notification for users connected to the Server-Sent Events stream (<c>GET /community/events</c>).
/// Published by the API (best effort, without the outbox) to a topic with one subscription per API instance -
/// every instance receives every notification and delivers it only to the recipients connected to that instance.
/// </summary>
/// <param name="Id">Notification identifier - sent as the SSE event id.</param>
/// <param name="RecipientIds">Users the notification is addressed to.</param>
/// <param name="Event">SSE event type (<see cref="RealtimeEvents" />).</param>
/// <param name="Data">SSE event data - the payload already serialized to JSON, so the handler does not need to know its type.</param>
/// <remarks>
/// Public only because Wolverine generates handler code in a separate assembly and has to reference it.
/// <see cref="MessageIdentityAttribute" /> gives the message a stable name on the wire, independent of the CLR type name.
/// </remarks>
[MessageIdentity("community.realtime-notification")]
public sealed record RealtimeNotification(Guid Id, IReadOnlyList<UserId> RecipientIds, string Event, string Data)
{
	public const string TopicName = "community.realtime-notifications";
}