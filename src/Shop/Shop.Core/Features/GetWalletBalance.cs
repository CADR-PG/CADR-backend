using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Services;
using System.Globalization;

namespace Shop.Core.Features;

internal sealed record GetWalletBalance(CurrentUser CurrentUser) : IHttpRequest;

internal sealed class GetWalletBalanceEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<GetWalletBalance, GetWalletBalanceHandler>("wallet-balance")
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");
}

internal sealed class GetWalletBalanceHandler(
	ShopDbContext dbContext,
	WalletCurrencyService walletCurrencyService
) : IHttpRequestHandler<GetWalletBalance>
{
	public async Task<IResult> Handle(GetWalletBalance request, CancellationToken cancellationToken)
	{
		// Only reads - the currency is resolved for display, nothing is saved here
		var currency = await walletCurrencyService.Resolve(request.CurrentUser.Id, cancellationToken);
		var wallet = await dbContext.Wallets.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == request.CurrentUser.Id, cancellationToken);
		var balance = wallet?.Ballance ?? 0;
		// Invariant culture: always "12.50 EUR" (a Polish server would write "12,50", which the frontend cannot parse)
		return Results.Ok(string.Create(CultureInfo.InvariantCulture, $"{balance / 100m:0.00} {currency}"));
	}
}