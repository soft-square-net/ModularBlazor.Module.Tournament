using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Migrations.MySql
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    ParticipantId = table.Column<int>(type: "int", nullable: false),
                    PlayerId = table.Column<int>(type: "int", nullable: false),
                    ShirtNumber = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_squad_members", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tournament_squad_members_tournament_participants_Participant~",
                        column: x => x.ParticipantId,
                        principalTable: "tournament_participants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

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
