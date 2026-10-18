using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedAttempts",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockedUntil",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sso_providers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    AdServer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AdPort = table.Column<int>(type: "integer", nullable: true),
                    AdUseSsl = table.Column<bool>(type: "boolean", nullable: false),
                    AdBaseDn = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AdDomain = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AdBindUser = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AdBindPassword = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AdLoginAttribute = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EntraTenantId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EntraClientId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EntraClientSecret = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EntraRedirectUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FedServiceEntityId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FedProviderEntityId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FedProviderLoginUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FedMetadataUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FedCertificate = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sso_providers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "system_settings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AppName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SupportEmail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LoginType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LoginBackgroundImage = table.Column<string>(type: "text", nullable: true),
                    RequirePeriodicPasswordChange = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordValidityDays = table.Column<int>(type: "integer", nullable: false),
                    MaxLoginAttempts = table.Column<int>(type: "integer", nullable: false),
                    LockoutMinutes = table.Column<int>(type: "integer", nullable: false),
                    SessionExpirationMinutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_system_settings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sso_providers_Name",
                table: "sso_providers",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sso_providers");

            migrationBuilder.DropTable(
                name: "system_settings");

            migrationBuilder.DropColumn(
                name: "FailedAttempts",
                table: "users");

            migrationBuilder.DropColumn(
                name: "LockedUntil",
                table: "users");
        }
    }
}
