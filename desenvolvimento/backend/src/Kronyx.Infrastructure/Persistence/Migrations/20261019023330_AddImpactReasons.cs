using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImpactReasons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "task_impacts",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "impact_reasons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_impact_reasons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_impact_reasons_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_impact_reasons_ProjectId_Name",
                table: "impact_reasons",
                columns: new[] { "ProjectId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "impact_reasons");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "task_impacts");
        }
    }
}
