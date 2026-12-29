using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class ProjectNavigation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "navigation_expanded",
                table: "projects",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "navigation_expanded",
                table: "projects");
        }
    }
}
