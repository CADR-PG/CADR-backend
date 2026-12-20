using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Payments.Stripe.Services;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Payments.Stripe.Endpoints;

internal readonly record struct CreateCustomer(
	CurrentUser CurrentUser,
	[FromServices] StripeCustomersService CustomersService);

internal sealed class CreateCustomerEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Payments;
	public static string Route => "create-customer";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError")
		.ProducesError(404, "`NotFoundError`");

	public static async Task<IResult> Handle([AsParameters] CreateCustomer request, CancellationToken cancellationToken)
	{
		var stripeCustomerId = await request.CustomersService.GetOrCreate(request.CurrentUser.Id, cancellationToken);
		if (stripeCustomerId is null)
			return Results.NotFound();

		return Results.Ok(new { StripeCustomerId = stripeCustomerId });
	}
}