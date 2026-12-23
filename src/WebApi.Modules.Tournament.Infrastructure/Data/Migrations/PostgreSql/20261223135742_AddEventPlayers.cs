using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddEventPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssistPlayerId",
                schema: "tournament",
                table: "match_events",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlayerId",
                schema: "tournament",
                table: "match_events",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_match_events_PlayerId",
                schema: "tournament",
                table: "match_events",
                column: "PlayerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_match_events_PlayerId",
                schema: "tournament",
                table: "match_events");

            migrationBuilder.DropColumn(
                name: "AssistPlayerId",
                schema: "tournament",
                table: "match_events");

            migrationBuilder.DropColumn(
                name: "PlayerId",
                schema: "tournament",
                table: "match_events");
        }
    }
}
