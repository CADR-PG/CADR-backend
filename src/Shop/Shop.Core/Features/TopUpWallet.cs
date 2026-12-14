using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Payments.Contracts;
using Payments.Contracts.Checkout;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shop.Core.Database;
using Shop.Core.Entities.Shopping.Order;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal sealed record TopUpWallet([FromBody] TopUpWallet.Data Body, CurrentUser CurrentUser) : IHttpRequest
{
	internal record Data(long Amount);

	internal record Result(Guid OrderId, Uri CheckoutUrl, string Currency);

	public const long MinAmount = 200;
	public const long MaxAmount = 100_000;
}

internal sealed class TopUpWalletEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<TopUpWallet, TopUpWalletHandler>("wallet/top-up")
		.Produces<TopUpWallet.Result>()
		.AddValidation<TopUpWallet.Data>()
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`NotFoundError`");
}

internal sealed class TopUpWalletHandler(
	ShopDbContext dbContext,
	WalletCurrencyService walletCurrencyService,
	IPaymentsProvider paymentsProvider
) : IHttpRequestHandler<TopUpWallet>
{
	private const string ProductId = "wallet-top-up";
	private const string ProductName = "CADR wallet top-up";

	public async Task<IResult> Handle(TopUpWallet request, CancellationToken cancellationToken)
	{
		var userId = request.CurrentUser.Id;
		var amount = request.Body.Amount;

		var currency = await walletCurrencyService.Resolve(userId, cancellationToken);
		var order = Order.CreateWalletTopUp(userId, amount, currency);

		var session = await paymentsProvider.CreateCheckoutSession(new CheckoutRequest(
			userId,
			ProductId,
			ProductName,
			amount,
			currency,
			Metadata: new Dictionary<string, string>
			{
				[PaymentMetadata.OrderId] = order.Id.ToString(),
			}), cancellationToken);
		if (session is null)
			return Results.NotFound();

		order.CheckoutSessionId = session.Id;
		await dbContext.Orders.AddAsync(order, cancellationToken);
		await dbContext.SaveChangesAsync(cancellationToken);

		return Results.Ok(new TopUpWallet.Result(order.Id, session.Url, currency));
	}
}

internal sealed class TopUpWalletValidator : AbstractValidator<TopUpWallet.Data>
{
	public TopUpWalletValidator()
	{
		RuleFor(x => x.Amount).InclusiveBetween(TopUpWallet.MinAmount, TopUpWallet.MaxAmount);
	}
}