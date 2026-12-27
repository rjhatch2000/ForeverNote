using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class NotebookInbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_inbox",
                table: "notebooks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // A notebook with this name is used as it is
            migrationBuilder.Sql(@"
                update notebooks set is_inbox = true where id = (
                    select id from notebooks where lower(trim(name)) = 'inbox'
                    order by coalesce(parent_notebook_id, '') <> '', id limit 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_inbox",
                table: "notebooks");
        }
    }
}
