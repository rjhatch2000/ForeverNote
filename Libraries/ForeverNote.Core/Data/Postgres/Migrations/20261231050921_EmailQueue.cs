using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class EmailQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "email_tries",
                table: "note_alerts");

            migrationBuilder.AddColumn<DateTime>(
                name: "expires_on_utc",
                table: "queued_emails",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "failed_on_utc",
                table: "queued_emails",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "kind",
                table: "queued_emails",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "last_error",
                table: "queued_emails",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_id",
                table: "queued_emails",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "user_id",
                table: "queued_emails",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "expires_on_utc",
                table: "queued_emails");

            migrationBuilder.DropColumn(
                name: "failed_on_utc",
                table: "queued_emails");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "queued_emails");

            migrationBuilder.DropColumn(
                name: "last_error",
                table: "queued_emails");

            migrationBuilder.DropColumn(
                name: "source_id",
                table: "queued_emails");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "queued_emails");

            migrationBuilder.AddColumn<int>(
                name: "email_tries",
                table: "note_alerts",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
