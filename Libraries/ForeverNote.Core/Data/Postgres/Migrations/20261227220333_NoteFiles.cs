using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class NoteFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "note_files",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    note_id = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "text", nullable: true),
                    size = table.Column<long>(type: "bigint", nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_note_files", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_note_files_note_id",
                table: "note_files",
                column: "note_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "note_files");
        }
    }
}
