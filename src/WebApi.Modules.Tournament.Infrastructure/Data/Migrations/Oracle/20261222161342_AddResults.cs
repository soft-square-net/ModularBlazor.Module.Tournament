using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AwayPenalties",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AwayScore",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HomePenalties",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HomeScore",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlayedAt",
                table: "tournament_matches",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AwayPenalties",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "AwayScore",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "HomePenalties",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "HomeScore",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "PlayedAt",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "tournament_matches");
        }
    }
}
