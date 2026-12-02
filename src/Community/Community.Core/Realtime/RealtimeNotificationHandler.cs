using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace Community.Core.Realtime;

/// <summary>
/// Delivers <see cref="RealtimeNotification" /> to the Server-Sent Events connections of this API instance.
/// Runs in the API only - registered explicitly in <see cref="CommunityModule.ConfigureRealtime" />
/// and excluded from the message broker handler discovery (<see cref="CommunityModule.ConfigureMessageHandlers" />).
/// </summary>
/// <remarks>Public only because Wolverine generates handler code in a separate assembly and has to reference it.</remarks>
public static class RealtimeNotificationHandler
{
	/// <summary>
	/// No retries - notifications are best effort, and a retry of a message received from a topic subscription
	/// (without Wolverine's system retry queue in the API) would be re-published to the topic and fanned out to every instance.
	/// </summary>
	public static void Configure(HandlerChain chain) => chain.OnAnyException().Discard();

	/// <summary>Recipients not connected to this instance are ignored.</summary>
	public static void Handle(RealtimeNotification notification, RealtimeConnectionRegistry registry)
		=> registry.Dispatch(notification);
}