using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shop.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class Shop_WalletCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Currency",
                schema: "Shop",
                table: "WalletTransactions",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                // All wallets were PLN-only before currencies were introduced
                defaultValue: "PLN");

            // Old default was lower case "pln"; normalize and fall back to PLN for anything unsupported
            migrationBuilder.Sql("""
                UPDATE "Shop"."ShopUsers"
                SET "PrefferedCurrency" = CASE WHEN upper("PrefferedCurrency") IN ('PLN', 'EUR', 'USD') THEN upper("PrefferedCurrency") ELSE 'PLN' END;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Currency_Allowed",
                schema: "Shop",
                table: "WalletTransactions",
                sql: "\"Currency\" IN ('PLN', 'EUR', 'USD')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopUsers_PrefferedCurrency_Allowed",
                schema: "Shop",
                table: "ShopUsers",
                sql: "\"PrefferedCurrency\" IN ('PLN', 'EUR', 'USD')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Currency_Allowed",
                schema: "Shop",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopUsers_PrefferedCurrency_Allowed",
                schema: "Shop",
                table: "ShopUsers");

            migrationBuilder.DropColumn(
                name: "Currency",
                schema: "Shop",
                table: "WalletTransactions");
        }
    }
}
