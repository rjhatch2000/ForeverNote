using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class NotebookSortOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 0 was for the ones that were never moved. The others keep their order.
            migrationBuilder.Sql(@"
                update notebooks set display_order = case when is_inbox then -999 else 999 end
                where is_inbox or display_order = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("update notebooks set display_order = 0 where display_order in (-999, 999)");
        }
    }
}
