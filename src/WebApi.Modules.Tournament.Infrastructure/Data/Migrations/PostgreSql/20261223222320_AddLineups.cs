using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddLineups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "match_lineup_entries",
                schema: "tournament",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MatchId = table.Column<int>(type: "integer", nullable: false),
                    TournamentId = table.Column<int>(type: "integer", nullable: false),
                    TeamId = table.Column<int>(type: "integer", nullable: false),
                    PlayerId = table.Column<int>(type: "integer", nullable: false),
                    Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ShirtNumber = table.Column<int>(type: "integer", nullable: true),
                    Captain = table.Column<bool>(type: "boolean", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_match_lineup_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_match_lineup_entries_matches_MatchId",
                        column: x => x.MatchId,
                        principalSchema: "tournament",
                        principalTable: "matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "match_substitutions",
                schema: "tournament",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MatchId = table.Column<int>(type: "integer", nullable: false),
                    TournamentId = table.Column<int>(type: "integer", nullable: false),
                    TeamId = table.Column<int>(type: "integer", nullable: false),
                    Minute = table.Column<int>(type: "integer", nullable: false),
                    PlayerOffId = table.Column<int>(type: "integer", nullable: false),
                    PlayerOnId = table.Column<int>(type: "integer", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_match_substitutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_match_substitutions_matches_MatchId",
                        column: x => x.MatchId,
                        principalSchema: "tournament",
                        principalTable: "matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_match_lineup_entries_MatchId_TeamId_PlayerId",
                schema: "tournament",
                table: "match_lineup_entries",
                columns: new[] { "MatchId", "TeamId", "PlayerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_match_lineup_entries_PlayerId",
                schema: "tournament",
                table: "match_lineup_entries",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_match_lineup_entries_TenantId",
                schema: "tournament",
                table: "match_lineup_entries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_match_lineup_entries_TournamentId",
                schema: "tournament",
                table: "match_lineup_entries",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_match_substitutions_MatchId",
                schema: "tournament",
                table: "match_substitutions",
                column: "MatchId");

            migrationBuilder.CreateIndex(
                name: "IX_match_substitutions_TenantId",
                schema: "tournament",
                table: "match_substitutions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_match_substitutions_TournamentId",
                schema: "tournament",
                table: "match_substitutions",
                column: "TournamentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "match_lineup_entries",
                schema: "tournament");

            migrationBuilder.DropTable(
                name: "match_substitutions",
                schema: "tournament");
        }
    }
}
