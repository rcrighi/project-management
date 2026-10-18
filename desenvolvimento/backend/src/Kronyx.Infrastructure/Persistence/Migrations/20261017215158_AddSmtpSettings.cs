using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSmtpSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SmtpEnabled",
                table: "system_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SmtpFromEmail",
                table: "system_settings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SmtpFromName",
                table: "system_settings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SmtpHost",
                table: "system_settings",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SmtpPasswordEncrypted",
                table: "system_settings",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SmtpPort",
                table: "system_settings",
                type: "integer",
                nullable: false,
                defaultValue: 587);

            migrationBuilder.AddColumn<string>(
                name: "SmtpSecurity",
                table: "system_settings",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "StartTls");

            migrationBuilder.AddColumn<string>(
                name: "SmtpUsername",
                table: "system_settings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SmtpEnabled",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpFromEmail",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpFromName",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpHost",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpPasswordEncrypted",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpPort",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpSecurity",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "SmtpUsername",
                table: "system_settings");
        }
    }
}
