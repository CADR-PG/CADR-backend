namespace Shop.Core.Entities.Payments;

public enum TransactionTypes
{
	OpeningBalance, // balance the wallet had before the history was introduced
	TopUp, // money added through Stripe Checkout
	Purchase, // game bought with wallet funds
}