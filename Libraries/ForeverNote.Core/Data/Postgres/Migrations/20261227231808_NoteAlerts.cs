using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class NoteAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "note_alerts",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    note_id = table.Column<string>(type: "text", nullable: true),
                    message = table.Column<string>(type: "text", nullable: true),
                    delivery = table.Column<int>(type: "integer", nullable: false),
                    start_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "text", nullable: true),
                    repeat = table.Column<string>(type: "text", nullable: true),
                    next_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    rang_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_ringing = table.Column<bool>(type: "boolean", nullable: false),
                    shown_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    email_try_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    email_tries = table.Column<int>(type: "integer", nullable: false),
                    emailed_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    email_error = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_note_alerts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_note_alerts_next_on_utc",
                table: "note_alerts",
                column: "next_on_utc");

            migrationBuilder.CreateIndex(
                name: "IX_note_alerts_note_id",
                table: "note_alerts",
                column: "note_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "note_alerts");
        }
    }
}
