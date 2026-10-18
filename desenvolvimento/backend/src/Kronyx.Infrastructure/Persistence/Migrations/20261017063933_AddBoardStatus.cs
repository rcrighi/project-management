using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBoardStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "schedule_tasks",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "New");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                table: "schedule_tasks");
        }
    }
}
