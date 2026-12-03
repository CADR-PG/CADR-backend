using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Community.Core.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddUserProfileAvatars : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AvatarChangedAt",
                schema: "Community",
                table: "UserProfiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AvatarChangesCount",
                schema: "Community",
                table: "UserProfiles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "HasAvatar",
                schema: "Community",
                table: "UserProfiles",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvatarChangedAt",
                schema: "Community",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "AvatarChangesCount",
                schema: "Community",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "HasAvatar",
                schema: "Community",
                table: "UserProfiles");
        }
    }
}
