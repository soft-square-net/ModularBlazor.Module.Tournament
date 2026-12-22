using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.Oracle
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
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    TournamentId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Order = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(32)", maxLength: 32, nullable: false),
                    Legs = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Rounds = table.Column<int>(type: "NUMBER(10)", nullable: false)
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
                });

            migrationBuilder.CreateTable(
                name: "tournament_matches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    StageId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TournamentId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Round = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Number = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Tie = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Leg = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Group = table.Column<string>(type: "NVARCHAR2(8)", maxLength: 8, nullable: true),
                    HomeTeamId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    AwayTeamId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    HomeSource = table.Column<string>(type: "NVARCHAR2(32)", maxLength: 32, nullable: true),
                    AwaySource = table.Column<string>(type: "NVARCHAR2(32)", maxLength: 32, nullable: true),
                    IsBye = table.Column<bool>(type: "BOOLEAN", nullable: false)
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
                });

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
