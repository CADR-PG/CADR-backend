using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Net.ServerSentEvents;

namespace Community.Core.Realtime;

/// <summary>
/// Sends a heartbeat event to every connection (idle connections are closed by proxies and load balancers)
/// and ends all event streams when the application is stopping.
/// </summary>
internal sealed class RealtimeHeartbeatService(
	RealtimeConnectionRegistry registry,
	IHostApplicationLifetime lifetime,
	IOptions<RealtimeSettings> settings,
	TimeProvider timeProvider
) : BackgroundService
{
	private static readonly SseItem<string> Heartbeat = new(string.Empty, RealtimeEvents.Heartbeat);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		// ApplicationStopping fires before the server waits for running requests - open SSE responses would delay the shutdown
		await using var stoppingRegistration = lifetime.ApplicationStopping.Register(registry.CompleteAll);

		using var timer = new PeriodicTimer(settings.Value.HeartbeatInterval, timeProvider);

		try
		{
			while (await timer.WaitForNextTickAsync(stoppingToken))
				registry.Broadcast(Heartbeat);
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
			// stopping
		}
	}
}