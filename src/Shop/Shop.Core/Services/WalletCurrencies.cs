namespace Shop.Core.Services;

/// <summary>Currencies a wallet can be kept in and how the default one is picked from the user's country.</summary>
public static class WalletCurrencies
{
	public const string Pln = "PLN";
	public const string Eur = "EUR";
	public const string Usd = "USD";

	public const string Default = Pln;

	public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal) { Pln, Eur, Usd };

	// Euro area members (as of 2026), English names as returned by ipapi.co
	private static readonly HashSet<string> EuroAreaCountries = new(StringComparer.OrdinalIgnoreCase)
	{
		"Austria", "Belgium", "Bulgaria", "Croatia", "Cyprus", "Estonia", "Finland", "France", "Germany", "Greece",
		"Ireland", "Italy", "Latvia", "Lithuania", "Luxembourg", "Malta", "Netherlands", "Portugal", "Slovakia",
		"Slovenia", "Spain",
	};

	/// <summary>EUR for the euro area, USD for the United States, PLN for everything else (including unknown).</summary>
	public static string FromCountry(string? country) => country switch
	{
		null => Default,
		_ when EuroAreaCountries.Contains(country) => Eur,
		_ when country.Equals("United States", StringComparison.OrdinalIgnoreCase) => Usd,
		_ => Default,
	};

	public static bool AreSame(string? first, string? second)
		=> string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}