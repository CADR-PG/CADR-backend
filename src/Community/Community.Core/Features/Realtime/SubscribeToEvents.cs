using Community.Core.Realtime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.ValueObjects;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;

namespace Community.Core.Features.Realtime;

internal record struct SubscribeToEvents(CurrentUser CurrentUser) : IHttpRequest;

internal sealed class SubscribeToEventsEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapGet<SubscribeToEvents, SubscribeToEventsHandler>("community/events")
		.WithDescription($"""
						  Server-Sent Events stream of the current user (`EventSource` with `withCredentials: true`).
						  The first event is `{RealtimeEvents.Ready}` - (re)load the state through the REST API after receiving it,
						  events missed while disconnected are not replayed. `{RealtimeEvents.Heartbeat}` is sent periodically.
						  Events: `{RealtimeEvents.ChatCreated}`, `{RealtimeEvents.ChatJoined}`, `{RealtimeEvents.ChatMessageCreated}`,
						  `{RealtimeEvents.ChatMessageUpdated}`, `{RealtimeEvents.ChatMessageDeleted}`, `{RealtimeEvents.ChatMessagePinned}`,
						  `{RealtimeEvents.ChatMessageUnpinned}`, `{RealtimeEvents.ChatReadState}`.
						  """)
		.Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");
}

internal sealed class SubscribeToEventsHandler(
	RealtimeConnectionRegistry registry,
	IOptions<RealtimeSettings> settings
) : IHttpRequestHandler<SubscribeToEvents>
{
	public Task<IResult> Handle(SubscribeToEvents request, CancellationToken cancellationToken)
		=> Task.FromResult<IResult>(TypedResults.ServerSentEvents(Stream(request.CurrentUser.Id, cancellationToken)));

	/// <summary>The connection lives as long as the response is enumerated - registered on start, unregistered when the request ends.</summary>
	public async IAsyncEnumerable<SseItem<string>> Stream(UserId userId, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		var connection = registry.Connect(userId, settings.Value.ConnectionBufferCapacity);

		// a disconnected client completes the channel - the stream ends gracefully instead of throwing
		using var disconnected = cancellationToken.Register(connection.Complete);

		try
		{
			yield return new SseItem<string>("{}", RealtimeEvents.Ready);

			await foreach (var item in connection.Reader.ReadAllAsync(CancellationToken.None))
				yield return item;
		}
		finally
		{
			registry.Disconnect(connection);
		}
	}
}