using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskUpdateTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "LastTaskUpdateReminderOn",
                table: "project_notification_settings",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TaskUpdateDays",
                table: "project_notification_settings",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastTaskUpdateReminderOn",
                table: "project_notification_settings");

            migrationBuilder.DropColumn(
                name: "TaskUpdateDays",
                table: "project_notification_settings");
        }
    }
}
