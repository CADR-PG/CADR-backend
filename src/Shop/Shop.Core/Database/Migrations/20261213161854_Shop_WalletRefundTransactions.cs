using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shop.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class Shop_WalletRefundTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_AmountSign",
                schema: "Shop",
                table: "WalletTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_AmountSign",
                schema: "Shop",
                table: "WalletTransactions",
                sql: "(\"TransactionType\" IN ('Purchase', 'Refund') AND \"Amount\" < 0) OR (\"TransactionType\" NOT IN ('Purchase', 'Refund') AND \"Amount\" > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_AmountSign",
                schema: "Shop",
                table: "WalletTransactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_AmountSign",
                schema: "Shop",
                table: "WalletTransactions",
                sql: "(\"TransactionType\" = 'Purchase' AND \"Amount\" < 0) OR (\"TransactionType\" <> 'Purchase' AND \"Amount\" > 0)");
        }
    }
}
