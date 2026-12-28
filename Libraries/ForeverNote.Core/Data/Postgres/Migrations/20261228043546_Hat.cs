using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Hat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ready_on_utc",
                table: "project_tasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "repeat",
                table: "project_tasks",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "hats",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    project_ids = table.Column<string[]>(type: "text[]", nullable: true),
                    priorities = table.Column<int[]>(type: "integer[]", nullable: true),
                    efforts = table.Column<int[]>(type: "integer[]", nullable: true),
                    is_to_do = table.Column<bool>(type: "boolean", nullable: true),
                    is_reward = table.Column<bool>(type: "boolean", nullable: true),
                    is_repeating = table.Column<bool>(type: "boolean", nullable: true),
                    task_id = table.Column<string>(type: "text", nullable: true),
                    skipped_task_ids = table.Column<string[]>(type: "text[]", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hats", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "task_completions",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    task_id = table.Column<string>(type: "text", nullable: true),
                    done_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    due_on = table.Column<DateOnly>(type: "date", nullable: true),
                    repeat = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_task_completions", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_project_tasks_ready_on_utc",
                table: "project_tasks",
                column: "ready_on_utc");

            migrationBuilder.CreateIndex(
                name: "IX_task_completions_task_id",
                table: "task_completions",
                column: "task_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "hats");

            migrationBuilder.DropTable(
                name: "task_completions");

            migrationBuilder.DropIndex(
                name: "IX_project_tasks_ready_on_utc",
                table: "project_tasks");

            migrationBuilder.DropColumn(
                name: "ready_on_utc",
                table: "project_tasks");

            migrationBuilder.DropColumn(
                name: "repeat",
                table: "project_tasks");
        }
    }
}
