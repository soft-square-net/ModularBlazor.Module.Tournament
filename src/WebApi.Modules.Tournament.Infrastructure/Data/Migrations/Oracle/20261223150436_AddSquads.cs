using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddSquads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tournament_squad_members",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    ParticipantId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PlayerId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ShirtNumber = table.Column<int>(type: "NUMBER(10)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_squad_members", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tournament_squad_members_tournament_participants_ParticipantId",
                        column: x => x.ParticipantId,
                        principalTable: "tournament_participants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tournament_squad_members_ParticipantId_PlayerId",
                table: "tournament_squad_members",
                columns: new[] { "ParticipantId", "PlayerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tournament_squad_members_TenantId",
                table: "tournament_squad_members",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tournament_squad_members");
        }
    }
}
