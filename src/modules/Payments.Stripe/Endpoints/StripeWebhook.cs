using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payments.Stripe.Contracts.Events;
using Payments.Stripe.Settings;
using Shared.Endpoints;
using Stripe;
using Stripe.Checkout;
using Wolverine;

namespace Payments.Stripe.Endpoints;

internal readonly record struct StripeWebhook(
	HttpRequest HttpRequest,
	[FromHeader(Name = "Stripe-Signature")] string? Signature,
	[FromServices] IOptions<StripeClientSettings> Options,
	[FromServices] IMessageBus MessageBus,
	[FromServices] IStripeClient StripeClient,
	[FromServices] ILogger<StripeWebhookEndpoint> Logger);

internal sealed partial class StripeWebhookEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Payments;
	public static string Route => "webhook";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AllowAnonymous()
		.ExcludeFromDescription();

	public static async Task<IResult> Handle([AsParameters] StripeWebhook request, CancellationToken cancellationToken)
	{
		if (string.IsNullOrEmpty(request.Signature))
			return Results.BadRequest();

		using var reader = new StreamReader(request.HttpRequest.Body);
		var json = await reader.ReadToEndAsync(cancellationToken);

		Event stripeEvent;
		try
		{
			stripeEvent = EventUtility.ConstructEvent(json, request.Signature, request.Options.Value.WebhookSecret, throwOnApiVersionMismatch: false);
		}
		catch (StripeException exception)
		{
			LogInvalidSignature(request.Logger, exception.Message);
			return Results.BadRequest();
		}

		var paymentId = stripeEvent.Data.Object switch
		{
			Session session => session.Id,
			Charge charge => await FindCheckoutSessionId(request.StripeClient, charge.PaymentIntentId, cancellationToken),
			Refund refund => await FindCheckoutSessionId(request.StripeClient, refund.PaymentIntentId, cancellationToken),
			_ => null,
		};

		if (paymentId is null)
			return Results.Ok();

		LogPaymentEventReceived(request.Logger, stripeEvent.Type, paymentId);

		await request.MessageBus.PublishAsync(new PaymentStatusChanged(paymentId), new DeliveryOptions { GroupId = paymentId });

		return Results.Ok();
	}

	private static async Task<string?> FindCheckoutSessionId(IStripeClient stripeClient, string? paymentIntentId, CancellationToken cancellationToken)
	{
		if (paymentIntentId is null) return null;

		var sessions = await new SessionService(stripeClient).ListAsync(
			new SessionListOptions { PaymentIntent = paymentIntentId, Limit = 1 },
			cancellationToken: cancellationToken);

		return sessions.Data.FirstOrDefault()?.Id;
	}

	[LoggerMessage(LogLevel.Information, "Stripe event {EventType} received for payment {PaymentId}")]
	private static partial void LogPaymentEventReceived(ILogger logger, string eventType, string paymentId);

	[LoggerMessage(LogLevel.Warning, "Stripe webhook signature verification failed: {Reason}")]
	private static partial void LogInvalidSignature(ILogger logger, string reason);
}