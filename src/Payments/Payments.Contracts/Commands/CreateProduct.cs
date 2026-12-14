using Wolverine.Attributes;

namespace Payments.Contracts.Commands;

[MessageIdentity("payments.create-product")]
public sealed record CreateProduct(
	string ProductId,
	string Name,
	string? Description,
	long Price,
	string Currency,
	IReadOnlyDictionary<string, string> Metadata);