using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class AddFixtures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tournament_stages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    Legs = table.Column<int>(type: "int", nullable: false),
                    Rounds = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_stages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tournament_stages_tournament_tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "tournament_tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tournament_matches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    StageId = table.Column<int>(type: "int", nullable: false),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    Round = table.Column<int>(type: "int", nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Tie = table.Column<int>(type: "int", nullable: false),
                    Leg = table.Column<int>(type: "int", nullable: false),
                    Group = table.Column<string>(type: "varchar(8)", maxLength: 8, nullable: true),
                    HomeTeamId = table.Column<int>(type: "int", nullable: true),
                    AwayTeamId = table.Column<int>(type: "int", nullable: true),
                    HomeSource = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true),
                    AwaySource = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true),
                    IsBye = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_matches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tournament_matches_tournament_stages_StageId",
                        column: x => x.StageId,
                        principalTable: "tournament_stages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_matches_StageId_Number",
                table: "tournament_matches",
                columns: new[] { "StageId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tournament_matches_TenantId",
                table: "tournament_matches",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_matches_TournamentId",
                table: "tournament_matches",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_stages_TenantId",
                table: "tournament_stages",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_stages_TournamentId_Order",
                table: "tournament_stages",
                columns: new[] { "TournamentId", "Order" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tournament_matches");

            migrationBuilder.DropTable(
                name: "tournament_stages");
        }
    }
}
