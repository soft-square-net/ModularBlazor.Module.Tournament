using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tournament_players",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    TeamId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: false),
                    ShirtNumber = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    Position = table.Column<string>(type: "NVARCHAR2(16)", maxLength: 16, nullable: false),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_players", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tournament_players_TeamId",
                table: "tournament_players",
                column: "TeamId");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_players_TenantId",
                table: "tournament_players",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tournament_players");
        }
    }
}
