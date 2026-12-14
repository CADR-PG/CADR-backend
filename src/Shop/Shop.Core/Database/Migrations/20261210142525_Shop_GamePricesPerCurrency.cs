using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shop.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class Shop_GamePricesPerCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Currency becomes part of the key - normalize existing values first (all current prices are PLN)
            migrationBuilder.Sql("UPDATE \"Shop\".\"Prices\" SET \"Currency\" = upper(\"Currency\");");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Prices",
                schema: "Shop",
                table: "Prices");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Prices",
                schema: "Shop",
                table: "Prices",
                columns: new[] { "GameId", "Currency" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Prices_Amount_NonNegative",
                schema: "Shop",
                table: "Prices",
                sql: "\"Amount\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Prices_Currency_Allowed",
                schema: "Shop",
                table: "Prices",
                sql: "\"Currency\" IN ('PLN', 'EUR', 'USD')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_Prices",
                schema: "Shop",
                table: "Prices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Prices_Amount_NonNegative",
                schema: "Shop",
                table: "Prices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Prices_Currency_Allowed",
                schema: "Shop",
                table: "Prices");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Prices",
                schema: "Shop",
                table: "Prices",
                column: "GameId");
        }
    }
}
