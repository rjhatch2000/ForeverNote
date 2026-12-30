using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class TrashDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_on_utc",
                table: "projects",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_on_utc",
                table: "project_tasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_on_utc",
                table: "notes",
                type: "timestamp with time zone",
                nullable: true);

            // Since when is unknown, so nothing is deleted without its 45 days
            foreach (var table in new[] { "projects", "project_tasks", "notes" })
                migrationBuilder.Sql($"update {table} set deleted_on_utc = now() where is_deleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "deleted_on_utc",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "deleted_on_utc",
                table: "project_tasks");

            migrationBuilder.DropColumn(
                name: "deleted_on_utc",
                table: "notes");
        }
    }
}
