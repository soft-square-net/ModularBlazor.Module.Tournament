using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddLiveScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LiveAwayScore",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LiveHomeScore",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LiveMinute",
                table: "tournament_matches",
                type: "NUMBER(10)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LiveAwayScore",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "LiveHomeScore",
                table: "tournament_matches");

            migrationBuilder.DropColumn(
                name: "LiveMinute",
                table: "tournament_matches");
        }
    }
}
