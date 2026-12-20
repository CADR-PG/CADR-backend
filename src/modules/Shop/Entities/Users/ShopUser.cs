using Shared.ValueObjects;
using Shop.Entities.Library;
using Shop.Services;
using System.ComponentModel.DataAnnotations;

namespace Shop.Entities.Users;

public class ShopUser
{
	public UserId Id { get; init; }

	[StringLength(3)]
	public string PrefferedCurrency { get; set; } = WalletCurrencies.Default;
	public ICollection<LibraryEntry> GamesLibrary { get; init; } = [];
}