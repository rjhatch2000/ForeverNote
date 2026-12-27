using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class NoteBodyHtml : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "body_is_html",
                table: "notes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "body_text",
                table: "notes",
                type: "text",
                nullable: true);

            // The editor of the Blazor app wrote HTML. Notes without tags are plain text.
            migrationBuilder.Sql(@"
                update notes set
                    body_is_html = true,
                    body_text = trim(replace(replace(replace(replace(replace(
                        regexp_replace(body, '<[^>]*>', ' ', 'g'),
                        '&nbsp;', ' '), '&lt;', '<'), '&gt;', '>'), '&quot;', '""'), '&amp;', '&'))
                where body ~* '<(p|div|br|span|b|i|u|s|strong|em|font|strike|a|ul|ol|li|h[1-6])(\s[^>]*)?/?>'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "body_is_html",
                table: "notes");

            migrationBuilder.DropColumn(
                name: "body_text",
                table: "notes");
        }
    }
}
