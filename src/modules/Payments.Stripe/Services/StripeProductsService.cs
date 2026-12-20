using Payments.Stripe.Contracts.Commands;
using Stripe;

namespace Payments.Stripe.Services;

public sealed class StripeProductsService(IStripeClient stripeClient)
{
	public Task Ensure(CreateProduct product, CancellationToken cancellationToken)
	{
		var options = new ProductCreateOptions
		{
			Id = product.ProductId,
			Name = product.Name,
			Description = string.IsNullOrWhiteSpace(product.Description) ? null : product.Description,
			Metadata = new Dictionary<string, string>(product.Metadata),
			DefaultPriceData = product.Price > 0
				? new ProductDefaultPriceDataOptions { UnitAmount = product.Price, Currency = product.Currency.ToLowerInvariant() }
				: null,
		};

		return Create(options, cancellationToken);
	}

	public Task Ensure(string productId, string name, CancellationToken cancellationToken)
		=> Create(new ProductCreateOptions { Id = productId, Name = name }, cancellationToken);

	private async Task Create(ProductCreateOptions options, CancellationToken cancellationToken)
	{
		try
		{
			await new ProductService(stripeClient).CreateAsync(options, cancellationToken: cancellationToken);
		}
		catch (StripeException exception) when (exception.StripeError?.Code == "resource_already_exists")
		{
		}
	}
}