using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class RemoveEmptyPictures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The very first versions left these behind. An image in the folder has null instead of nothing, so it stays.
            _ = migrationBuilder.Sql("""
                delete from pictures p
                where octet_length(p.picture_binary) = 0
                    and not exists (select 1 from notes n where n.note_pictures::text like '%' || p.id || '%')
                    and not exists (select 1 from notebooks n where n.picture_id = p.id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // There was nothing in them
        }
    }
}
