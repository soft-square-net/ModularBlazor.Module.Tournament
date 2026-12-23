using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class AddLineups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tournament_match_lineup_entries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    MatchId = table.Column<int>(type: "int", nullable: false),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    TeamId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                    ShirtNumber = table.Column<int>(type: "int", nullable: true),
                    Captain = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_match_lineup_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tournament_match_lineup_entries_tournament_matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "tournament_matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tournament_match_substitutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    MatchId = table.Column<int>(type: "int", nullable: false),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    TeamId = table.Column<int>(type: "int", nullable: false),
                    Minute = table.Column<int>(type: "int", nullable: false),
                    PlayerOffId = table.Column<int>(type: "int", nullable: false),
                    PlayerOnId = table.Column<int>(type: "int", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_match_substitutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tournament_match_substitutions_tournament_matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "tournament_matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_lineup_entries_MatchId_TeamId_PlayerId",
                table: "tournament_match_lineup_entries",
                columns: new[] { "MatchId", "TeamId", "PlayerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_lineup_entries_PlayerId",
                table: "tournament_match_lineup_entries",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_lineup_entries_TenantId",
                table: "tournament_match_lineup_entries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_lineup_entries_TournamentId",
                table: "tournament_match_lineup_entries",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_substitutions_MatchId",
                table: "tournament_match_substitutions",
                column: "MatchId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_substitutions_TenantId",
                table: "tournament_match_substitutions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_match_substitutions_TournamentId",
                table: "tournament_match_substitutions",
                column: "TournamentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tournament_match_lineup_entries");

            migrationBuilder.DropTable(
                name: "tournament_match_substitutions");
        }
    }
}
