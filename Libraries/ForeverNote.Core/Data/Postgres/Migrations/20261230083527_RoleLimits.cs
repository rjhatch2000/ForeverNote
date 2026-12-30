using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class RoleLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "max_megabytes",
                table: "roles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_notebooks",
                table: "roles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_notes",
                table: "roles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_projects",
                table: "roles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "max_tasks",
                table: "roles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "size",
                table: "pictures",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "size",
                table: "note_recordings",
                type: "bigint",
                nullable: true);

            // The ones that are in a folder are measured by the task that counts for the reports
            migrationBuilder.Sql("""
                update pictures set size = octet_length(picture_binary) where picture_binary is not null;
                update note_recordings set size = octet_length(content) where content is not null;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "max_megabytes",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "max_notebooks",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "max_notes",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "max_projects",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "max_tasks",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "size",
                table: "pictures");

            migrationBuilder.DropColumn(
                name: "size",
                table: "note_recordings");
        }
    }
}
