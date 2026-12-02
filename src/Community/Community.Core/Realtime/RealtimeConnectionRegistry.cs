using Shared.ValueObjects;
using System.Globalization;
using System.Net.ServerSentEvents;

namespace Community.Core.Realtime;

/// <summary>
/// Server-Sent Events connections of the current API instance (singleton). A user can be connected many times (tabs, devices).
/// </summary>
/// <remarks>Public only because Wolverine generates handler code in a separate assembly and has to reference it.</remarks>
public sealed class RealtimeConnectionRegistry
{
	private readonly Lock _lock = new();
	private readonly Dictionary<UserId, List<RealtimeConnection>> _connections = [];
	private bool _isStopping;

	internal RealtimeConnection Connect(UserId userId, int bufferCapacity)
	{
		var connection = new RealtimeConnection(userId, bufferCapacity);

		lock (_lock)
		{
			if (!_connections.TryGetValue(userId, out var userConnections))
				_connections[userId] = userConnections = [];

			userConnections.Add(connection);

			// the application is shutting down - the stream ends right away
			if (_isStopping) connection.Complete();
		}

		return connection;
	}

	internal void Disconnect(RealtimeConnection connection)
	{
		lock (_lock)
		{
			if (_connections.TryGetValue(connection.UserId, out var userConnections)
				&& userConnections.Remove(connection)
				&& userConnections.Count == 0)
			{
				_connections.Remove(connection.UserId);
			}
		}
	}

	internal bool IsConnected(UserId userId)
	{
		lock (_lock) return _connections.ContainsKey(userId);
	}

	/// <summary>
	/// Sends the notification to the connections of its recipients connected to this instance - the others are ignored
	/// (connected to another instance or not connected at all).
	/// </summary>
	internal void Dispatch(RealtimeNotification notification)
	{
		var item = new SseItem<string>(notification.Data, notification.Event)
		{
			EventId = notification.Id.ToString("N", CultureInfo.InvariantCulture)
		};

		lock (_lock)
		{
			var recipientConnections = notification.RecipientIds
				.Distinct()
				.SelectMany(recipientId => _connections.GetValueOrDefault(recipientId) ?? []);

			foreach (var connection in recipientConnections)
				connection.Send(item);
		}
	}

	internal void Broadcast(SseItem<string> item)
	{
		lock (_lock)
		{
			foreach (var connection in AllConnections())
				connection.Send(item);
		}
	}

	/// <summary>Ends all event streams (application shutdown) - open SSE responses would otherwise delay it.</summary>
	internal void CompleteAll()
	{
		lock (_lock)
		{
			_isStopping = true;

			foreach (var connection in AllConnections())
				connection.Complete();
		}
	}

	private IEnumerable<RealtimeConnection> AllConnections() => _connections.Values.SelectMany(connections => connections);
}