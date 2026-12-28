using Shared.Settings;
using System.ComponentModel.DataAnnotations;

namespace Community.Realtime;

/// <summary>Server-Sent Events settings (<c>Community:Realtime</c>) - every value is optional.</summary>
internal sealed record RealtimeSettings : ISettings
{
	public static string SectionName => "Community:Realtime";

	/// <summary>
	/// Identifier of the API instance - part of its topic subscription name (max 37 characters).
	/// Random by default, so every started instance gets its own subscription.
	/// </summary>
	[Required, MaxLength(37)]
	public string InstanceId { get; init; } = Guid.NewGuid().ToString("N");

	/// <summary>Interval of the heartbeat event sent to every connection.</summary>
	[PositiveDuration]
	public TimeSpan HeartbeatInterval { get; init; } = TimeSpan.FromSeconds(20);

	/// <summary>Events buffered per connection - a client that does not keep up is disconnected (and has to reconnect and resynchronize).</summary>
	[Range(1, 10_000)]
	public int ConnectionBufferCapacity { get; init; } = 256;

	/// <summary>Notifications not delivered within this time are dropped - they are useless when stale.</summary>
	[PositiveDuration]
	public TimeSpan MessageTimeToLive { get; init; } = TimeSpan.FromSeconds(30);

	public string SubscriptionName => $"api-realtime-{InstanceId}";
}