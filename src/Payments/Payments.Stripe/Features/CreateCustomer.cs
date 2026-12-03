using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Payments.Stripe.Services;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Payments.Stripe.Features;

internal sealed record CreateCustomer(CurrentUser CurrentUser) : IHttpRequest;

internal sealed class CreateCustomerEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<CreateCustomer, CreateCustomerHandler>("create-customer")
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError")
		.ProducesError(404, "`NotFoundError`");
}

internal sealed class CreateCustomerHandler(StripeCustomersService customersService) : IHttpRequestHandler<CreateCustomer>
{
	public async Task<IResult> Handle(CreateCustomer request, CancellationToken cancellationToken)
	{
		var stripeCustomerId = await customersService.GetOrCreate(request.CurrentUser.Id, cancellationToken);
		if (stripeCustomerId is null)
			return Results.NotFound();

		return Results.Ok(new { StripeCustomerId = stripeCustomerId });
	}
}