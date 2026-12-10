using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shop.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class Shop_WalletLedgerAndConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A NULL balance used to pass the "enough funds" check - treat it as an empty wallet
            migrationBuilder.Sql("UPDATE \"Shop\".\"Wallets\" SET \"Ballance\" = 0 WHERE \"Ballance\" IS NULL;");

            migrationBuilder.AlterColumn<long>(
                name: "Ballance",
                schema: "Shop",
                table: "Wallets",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "WalletTransactions",
                schema: "Shop",
                columns: table => new
                {
                    TransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    WalletId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<long>(type: "bigint", nullable: false),
                    TransactionType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TransactionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletTransactions", x => x.TransactionId);
                    table.CheckConstraint("CK_WalletTransactions_AmountSign", "(\"TransactionType\" = 'Purchase' AND \"Amount\" < 0) OR (\"TransactionType\" <> 'Purchase' AND \"Amount\" > 0)");
                    table.ForeignKey(
                        name: "FK_WalletTransactions_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalSchema: "Shop",
                        principalTable: "Wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Existing balances get an opening entry, so balance == sum of the wallet's history from now on
            migrationBuilder.Sql("""
                INSERT INTO "Shop"."WalletTransactions" ("TransactionId", "WalletId", "UserId", "OrderId", "Amount", "TransactionType", "TransactionDate")
                SELECT gen_random_uuid(), "Id", "UserId", NULL, "Ballance", 'OpeningBalance', now()
                FROM "Shop"."Wallets"
                WHERE "Ballance" > 0;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Wallets_Ballance_NonNegative",
                schema: "Shop",
                table: "Wallets",
                sql: "\"Ballance\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_OrderId_TransactionType",
                schema: "Shop",
                table: "WalletTransactions",
                columns: new[] { "OrderId", "TransactionType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_WalletId",
                schema: "Shop",
                table: "WalletTransactions",
                column: "WalletId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WalletTransactions",
                schema: "Shop");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Wallets_Ballance_NonNegative",
                schema: "Shop",
                table: "Wallets");

            migrationBuilder.AlterColumn<long>(
                name: "Ballance",
                schema: "Shop",
                table: "Wallets",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");
        }
    }
}
