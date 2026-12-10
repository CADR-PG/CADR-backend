using Shared.ValueObjects;
using Shop.Core.Entities.Library;
using Shop.Core.Services;
using System.ComponentModel.DataAnnotations;

namespace Shop.Core.Entities.Users;

public class ShopUser
{
	public UserId Id { get; init; }

	// PLN / EUR / USD - also the currency of the user's wallet. Set by WalletService from the login country
	// and locked once the wallet has any history, so an existing balance never changes its meaning.
	[StringLength(3)]
	public string PrefferedCurrency { get; set; } = WalletCurrencies.Default;
	public ICollection<LibraryEntry> GamesLibrary { get; init; } = [];
}