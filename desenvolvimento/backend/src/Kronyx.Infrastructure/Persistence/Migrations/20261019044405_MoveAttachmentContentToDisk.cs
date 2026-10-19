using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kronyx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoveAttachmentContentToDisk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os bytes passam a ficar em disco; o conteúdo antigo (coluna) não tem como ser movido por SQL, então os registros antigos saem.
            migrationBuilder.Sql("DELETE FROM task_attachments;");

            migrationBuilder.DropColumn(
                name: "Content",
                table: "task_attachments");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Content",
                table: "task_attachments",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);
        }
    }
}
