using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shop.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class Shop_ShopUserPreferredCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PrefferedCurrency",
                schema: "Shop",
                table: "ShopUsers",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "pln");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrefferedCurrency",
                schema: "Shop",
                table: "ShopUsers");
        }
    }
}
