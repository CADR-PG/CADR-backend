using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Payments.Contracts;
using Payments.Contracts.Checkout;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Payments.Stripe.Features;

internal sealed record Pay([FromBody] Pay.Data Body, CurrentUser CurrentUser) : IHttpRequest
{
	internal record Data(long Amount, string Currency);
}

internal sealed class PayEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<Pay, PayHandler>("pay")
		.RequireAuthorization()
		.Produces<CheckoutSession>()
		.ProducesError(401, "`UnauthorizedError")
		.ProducesError(404, "`NotFoundError`");
}

internal sealed class PayHandler(IPaymentsProvider paymentsProvider) : IHttpRequestHandler<Pay>
{
	public async Task<IResult> Handle(Pay request, CancellationToken cancellationToken)
	{
		var checkoutRequest = new CheckoutRequest(
			request.CurrentUser.Id,
			ProductId: "test-product",
			ProductName: "Test product",
			request.Body.Amount,
			request.Body.Currency,
			Metadata: new Dictionary<string, string>());

		var session = await paymentsProvider.CreateCheckoutSession(checkoutRequest, cancellationToken);
		if (session is null)
			return Results.NotFound();

		return Results.Ok(session);
	}
}