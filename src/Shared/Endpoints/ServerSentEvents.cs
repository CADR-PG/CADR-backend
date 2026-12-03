using Microsoft.AspNetCore.Builder;

namespace Shared.Endpoints;

/// <summary>Event of a Server-Sent Events stream - documented in the OpenAPI document of the endpoint.</summary>
/// <param name="EventType">SSE <c>event</c> field.</param>
/// <param name="DataType">Type serialized to JSON in the SSE <c>data</c> field - <c>null</c> when the event carries no data.</param>
public sealed record ServerSentEventMetadata(string EventType, Type? DataType, string Description);

public static class ServerSentEventsExtensions
{
	public const string ContentType = "text/event-stream";

	/// <summary>Documents an event of the Server-Sent Events stream - <typeparamref name="TData" /> is sent as JSON in the <c>data</c> field.</summary>
	public static RouteHandlerBuilder ProducesServerSentEvent<TData>(this RouteHandlerBuilder builder, string eventType, string description)
		=> builder.WithMetadata(new ServerSentEventMetadata(eventType, typeof(TData), description));

	/// <summary>Documents an event of the Server-Sent Events stream without data.</summary>
	public static RouteHandlerBuilder ProducesServerSentEvent(this RouteHandlerBuilder builder, string eventType, string description)
		=> builder.WithMetadata(new ServerSentEventMetadata(eventType, null, description));
}