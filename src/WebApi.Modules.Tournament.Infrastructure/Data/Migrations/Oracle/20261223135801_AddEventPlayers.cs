using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddEventPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssistPlayerId",
                table: "tournament_match_events",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlayerId",
                table: "tournament_match_events",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_events_PlayerId",
                table: "tournament_match_events",
                column: "PlayerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tournament_match_events_PlayerId",
                table: "tournament_match_events");

            migrationBuilder.DropColumn(
                name: "AssistPlayerId",
                table: "tournament_match_events");

            migrationBuilder.DropColumn(
                name: "PlayerId",
                table: "tournament_match_events");
        }
    }
}
