using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddLiveScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LiveAwayScore",
                schema: "tournament",
                table: "matches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LiveHomeScore",
                schema: "tournament",
                table: "matches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LiveMinute",
                schema: "tournament",
                table: "matches",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LiveAwayScore",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "LiveHomeScore",
                schema: "tournament",
                table: "matches");

            migrationBuilder.DropColumn(
                name: "LiveMinute",
                schema: "tournament",
                table: "matches");
        }
    }
}
