using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payments.Stripe.Messages;
using Payments.Stripe.Settings;
using Shared.Endpoints;
using Stripe;
using Wolverine;

namespace Payments.Stripe.Features;

internal sealed record StripeWebhook(
	HttpRequest HttpRequest,
	[FromHeader(Name = "Stripe-Signature")] string? Signature) : IHttpRequest;

internal sealed class StripeWebhookEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<StripeWebhook, StripeWebhookHandler>("webhook")
		.AllowAnonymous()
		.ExcludeFromDescription();
}

internal sealed partial class StripeWebhookHandler(
	IOptions<StripeClientSettings> options,
	IMessageBus messageBus,
	ILogger<StripeWebhookHandler> logger
) : IHttpRequestHandler<StripeWebhook>
{
	public async Task<IResult> Handle(StripeWebhook request, CancellationToken cancellationToken)
	{
		if (string.IsNullOrEmpty(request.Signature))
			return Results.BadRequest();

		using var reader = new StreamReader(request.HttpRequest.Body);
		var json = await reader.ReadToEndAsync(cancellationToken);

		Event stripeEvent;
		try
		{
			stripeEvent = EventUtility.ConstructEvent(json, request.Signature, options.Value.WebhookSecret, throwOnApiVersionMismatch: false);
		}
		catch (StripeException exception)
		{
			LogInvalidSignature(exception.Message);
			return Results.BadRequest();
		}

		await messageBus.PublishAsync(new StripeEventReceived(stripeEvent.Id, stripeEvent.Type, json));

		return Results.Ok();
	}

	[LoggerMessage(LogLevel.Warning, "Stripe webhook signature verification failed: {Reason}")]
	private partial void LogInvalidSignature(string reason);
}