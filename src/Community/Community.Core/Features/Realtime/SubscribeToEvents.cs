using Community.Core.Models.Chats;
using Community.Core.Realtime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;

namespace Community.Core.Features.Realtime;

internal readonly record struct SubscribeToEvents(
	CurrentUser CurrentUser,
	[FromServices] RealtimeConnectionRegistry Registry,
	[FromServices] IOptions<RealtimeSettings> Settings
);

internal sealed class SubscribeToEventsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Realtime;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.WithDescription("""
						 Server-Sent Events stream of the current user (`EventSource` with `withCredentials: true`).
						 (Re)load the state through the REST API after the `ready` event - events missed while disconnected are not replayed.
						 """)
		.ProducesServerSentEvent(RealtimeEvents.Ready, "First event of every connection - (re)load the state through the REST API.")
		.ProducesServerSentEvent(RealtimeEvents.Heartbeat, "Sent periodically to keep the connection open.")
		.ProducesServerSentEvent<ChatReadModel>(RealtimeEvents.ChatCreated,
			"A direct chat was created - sent to both users, each with their own view of the chat.")
		.ProducesServerSentEvent<ChatReadModel>(RealtimeEvents.ChatJoined,
			"The user joined a group chat - created it, was added or re-added. Sent to the joined users, each with their own view of the chat.")
		.ProducesServerSentEvent<ChatMessageCreatedEvent>(RealtimeEvents.ChatMessageCreated,
			"A message was sent - to all chat participants, including the author (`clientMessageId` identifies the optimistically rendered message).")
		.ProducesServerSentEvent<ChatMessageUpdatedEvent>(RealtimeEvents.ChatMessageUpdated, "A message was edited - to all chat participants.")
		.ProducesServerSentEvent<ChatMessageDeletedEvent>(RealtimeEvents.ChatMessageDeleted, "A message was deleted - to all chat participants.")
		.ProducesServerSentEvent<ChatMessagePinnedEvent>(RealtimeEvents.ChatMessagePinned,
			"A message was pinned - to all chat participants, with the pin and the chat event message added with it.")
		.ProducesServerSentEvent<ChatMessageUnpinnedEvent>(RealtimeEvents.ChatMessageUnpinned, "A message was unpinned - to all chat participants.")
		.ProducesServerSentEvent<ChatReadStateChangedEvent>(RealtimeEvents.ChatReadState,
			"A participant read the chat up to a message - to all chat participants.")
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static Task<IResult> Handle([AsParameters] SubscribeToEvents request, CancellationToken cancellationToken)
		=> Task.FromResult<IResult>(TypedResults.ServerSentEvents(Stream(request, cancellationToken)));

	/// <summary>The connection lives as long as the response is enumerated - registered on start, unregistered when the request ends.</summary>
	public static async IAsyncEnumerable<SseItem<string>> Stream(SubscribeToEvents request, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		var registry = request.Registry;
		var settings = request.Settings;

		var connection = registry.Connect(request.CurrentUser.Id, settings.Value.ConnectionBufferCapacity);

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
