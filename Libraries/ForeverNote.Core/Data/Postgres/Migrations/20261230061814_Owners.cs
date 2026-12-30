using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Owners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_admin",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "task_completions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "projects",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "project_tasks",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "pictures",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "notes",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "notebooks",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "note_recordings",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "note_files",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "note_alerts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "hats",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "bingo_cards",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_task_completions_user_id",
                table: "task_completions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_projects_user_id",
                table: "projects",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_tasks_user_id",
                table: "project_tasks",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_pictures_user_id",
                table: "pictures",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_notes_user_id",
                table: "notes",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_notebooks_user_id",
                table: "notebooks",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_note_recordings_user_id",
                table: "note_recordings",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_note_files_user_id",
                table: "note_files",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_note_alerts_user_id",
                table: "note_alerts",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_hats_user_id",
                table: "hats",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_bingo_cards_user_id",
                table: "bingo_cards",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_task_completions_user_id",
                table: "task_completions");

            migrationBuilder.DropIndex(
                name: "IX_projects_user_id",
                table: "projects");

            migrationBuilder.DropIndex(
                name: "IX_project_tasks_user_id",
                table: "project_tasks");

            migrationBuilder.DropIndex(
                name: "IX_pictures_user_id",
                table: "pictures");

            migrationBuilder.DropIndex(
                name: "IX_notes_user_id",
                table: "notes");

            migrationBuilder.DropIndex(
                name: "IX_notebooks_user_id",
                table: "notebooks");

            migrationBuilder.DropIndex(
                name: "IX_note_recordings_user_id",
                table: "note_recordings");

            migrationBuilder.DropIndex(
                name: "IX_note_files_user_id",
                table: "note_files");

            migrationBuilder.DropIndex(
                name: "IX_note_alerts_user_id",
                table: "note_alerts");

            migrationBuilder.DropIndex(
                name: "IX_hats_user_id",
                table: "hats");

            migrationBuilder.DropIndex(
                name: "IX_bingo_cards_user_id",
                table: "bingo_cards");

            migrationBuilder.DropColumn(
                name: "is_admin",
                table: "users");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "task_completions");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "projects");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "project_tasks");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "pictures");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "notes");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "notebooks");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "note_recordings");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "note_files");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "note_alerts");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "hats");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "bingo_cards");
        }
    }
}
