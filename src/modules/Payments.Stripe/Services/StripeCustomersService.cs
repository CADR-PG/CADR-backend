using Microsoft.EntityFrameworkCore;
using Payments.Stripe.Database;
using Payments.Stripe.Entities;
using Shared.ValueObjects;
using Stripe;

namespace Payments.Stripe.Services;

public sealed class StripeCustomersService(PaymentsStripeDbContext dbContext, IStripeClient stripeClient)
{
	public async Task<string?> GetOrCreate(UserId userId, CancellationToken cancellationToken)
	{
		var existing = await dbContext.StripeCustomers
			.Where(customer => customer.UserId == userId)
			.Select(customer => customer.StripeCustomerId)
			.FirstOrDefaultAsync(cancellationToken);
		if (existing is not null) return existing;

		var user = await dbContext.Users.FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);
		if (user is null) return null;

		var options = new CustomerCreateOptions
		{
			Email = user.Email,
			Metadata = new Dictionary<string, string> { ["userId"] = userId.Value.ToString() },
		};
		var requestOptions = new RequestOptions { IdempotencyKey = $"customer-{userId.Value}" };
		var customer = await new CustomerService(stripeClient).CreateAsync(options, requestOptions, cancellationToken);

		await dbContext.StripeCustomers.AddAsync(new StripeCutomer { UserId = userId, StripeCustomerId = customer.Id }, cancellationToken);
		await dbContext.SaveChangesAsync(cancellationToken);

		return customer.Id;
	}

	public Task<UserId?> FindUser(string? stripeCustomerId, CancellationToken cancellationToken)
		=> dbContext.StripeCustomers
			.Where(customer => customer.StripeCustomerId == stripeCustomerId)
			.Select(customer => (UserId?)customer.UserId)
			.FirstOrDefaultAsync(cancellationToken);
}