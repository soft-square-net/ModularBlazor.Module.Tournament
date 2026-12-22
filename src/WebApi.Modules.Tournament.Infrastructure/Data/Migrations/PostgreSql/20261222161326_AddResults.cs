using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AwayPenalties",
                schema: "tournament",
                table: "matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AwayScore",
                schema: "tournament",
                table: "matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HomePenalties",
                schema: "tournament",
                table: "matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HomeScore",
                schema: "tournament",
                table: "matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlayedAt",
                schema: "tournament",
                table: "matches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "tournament",
                table: "matches",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AwayPenalties",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "AwayScore",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "HomePenalties",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "HomeScore",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "PlayedAt",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "tournament",
                table: "matches");
        }
    }
}
