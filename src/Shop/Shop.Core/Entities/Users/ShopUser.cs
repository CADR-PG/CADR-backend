using Shared.ValueObjects;
using Shop.Core.Entities.Library;
using Shop.Core.Services;
using System.ComponentModel.DataAnnotations;

namespace Shop.Core.Entities.Users;

public class ShopUser
{
	public UserId Id { get; init; }

	[StringLength(3)]
	public string PrefferedCurrency { get; set; } = WalletCurrencies.Default;
	public ICollection<LibraryEntry> GamesLibrary { get; init; } = [];
}