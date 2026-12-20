using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Services;
using System.Globalization;

namespace Shop.Core.Features;

internal readonly record struct GetWalletBalance(
	CurrentUser CurrentUser,
	[FromServices] ShopDbContext DbContext,
	[FromServices] WalletCurrencyService WalletCurrencyService);

internal sealed class GetWalletBalanceEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "wallet-balance";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetWalletBalance request, CancellationToken cancellationToken)
	{
		var currency = await request.WalletCurrencyService.Resolve(request.CurrentUser.Id, cancellationToken);
		var wallet = await request.DbContext.Wallets.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == request.CurrentUser.Id, cancellationToken);
		var balance = wallet?.Ballance ?? 0;
		return Results.Ok(string.Create(CultureInfo.InvariantCulture, $"{balance / 100m:0.00} {currency}"));
	}
}