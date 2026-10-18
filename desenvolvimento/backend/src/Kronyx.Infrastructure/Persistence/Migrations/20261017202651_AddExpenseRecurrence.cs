using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExpenseRecurrence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRecurring",
                table: "project_expenses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Recurrence",
                table: "project_expenses",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRecurring",
                table: "project_expenses");

            migrationBuilder.DropColumn(
                name: "Recurrence",
                table: "project_expenses");
        }
    }
}
