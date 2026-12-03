using Shared.ValueObjects;
using System.Net.ServerSentEvents;
using System.Threading.Channels;

namespace Community.Core.Realtime;

/// <summary>
/// Server-Sent Events connection (browser tab / device) of a user - events are buffered in a bounded channel,
/// written by the message handler and the heartbeat, read by the SSE response.
/// </summary>
internal sealed class RealtimeConnection(UserId userId, int bufferCapacity)
{
	private readonly Channel<SseItem<string>> _channel = Channel.CreateBounded<SseItem<string>>(
		new BoundedChannelOptions(bufferCapacity) { SingleReader = true });

	public UserId UserId { get; } = userId;

	public ChannelReader<SseItem<string>> Reader => _channel.Reader;

	/// <summary>
	/// Never blocks. A client that does not keep up (full buffer) is disconnected instead of silently losing events -
	/// it reconnects and resynchronizes its state.
	/// </summary>
	public void Send(SseItem<string> item)
	{
		if (!_channel.Writer.TryWrite(item)) Complete();
	}

	/// <summary>Ends the event stream - the SSE response finishes after the buffered events are sent.</summary>
	public void Complete() => _channel.Writer.TryComplete();
}