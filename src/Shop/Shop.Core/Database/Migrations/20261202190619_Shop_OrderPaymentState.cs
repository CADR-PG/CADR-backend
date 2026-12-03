using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shop.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class Shop_OrderPaymentState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Amount",
                schema: "Shop",
                table: "Orders",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "CheckoutSessionId",
                schema: "Shop",
                table: "Orders",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                schema: "Shop",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                schema: "Shop",
                table: "Orders",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GameId",
                schema: "Shop",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                schema: "Shop",
                table: "Orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "Shop",
                table: "Orders",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("""
                UPDATE "Shop"."Orders" AS o
                SET "UserId" = l."UserId", "GameId" = l."GameId", "CreatedAt" = l."AcquiredAt", "Status" = 2
                FROM "Shop"."LibraryEntries" AS l
                WHERE l."OrderId" = o."Id";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CheckoutSessionId",
                schema: "Shop",
                table: "Orders",
                column: "CheckoutSessionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_UserId_GameId",
                schema: "Shop",
                table: "Orders",
                columns: new[] { "UserId", "GameId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_CheckoutSessionId",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_UserId_GameId",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Amount",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CheckoutSessionId",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Currency",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "GameId",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "Shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "Shop",
                table: "Orders");
        }
    }
}
