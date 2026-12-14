using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payments.Contracts.Events;
using Payments.Stripe.Settings;
using Shared.Endpoints;
using Stripe;
using Stripe.Checkout;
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
	IStripeClient stripeClient,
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

		var paymentId = stripeEvent.Data.Object switch
		{
			Session session => session.Id,
			Charge charge => await FindCheckoutSessionId(charge.PaymentIntentId, cancellationToken),
			Refund refund => await FindCheckoutSessionId(refund.PaymentIntentId, cancellationToken),
			_ => null,
		};

		if (paymentId is null)
			return Results.Ok();

		LogPaymentEventReceived(stripeEvent.Type, paymentId);

		await messageBus.PublishAsync(new PaymentStatusChanged(paymentId), new DeliveryOptions { GroupId = paymentId });

		return Results.Ok();
	}

	private async Task<string?> FindCheckoutSessionId(string? paymentIntentId, CancellationToken cancellationToken)
	{
		if (paymentIntentId is null) return null;

		var sessions = await new SessionService(stripeClient).ListAsync(
			new SessionListOptions { PaymentIntent = paymentIntentId, Limit = 1 },
			cancellationToken: cancellationToken);

		return sessions.Data.FirstOrDefault()?.Id;
	}

	[LoggerMessage(LogLevel.Information, "Stripe event {EventType} received for payment {PaymentId}")]
	private partial void LogPaymentEventReceived(string eventType, string paymentId);

	[LoggerMessage(LogLevel.Warning, "Stripe webhook signature verification failed: {Reason}")]
	private partial void LogInvalidSignature(string reason);
}