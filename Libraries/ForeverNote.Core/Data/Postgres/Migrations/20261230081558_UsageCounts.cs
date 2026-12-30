using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class UsageCounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usage_counts",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    notebooks = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<int>(type: "integer", nullable: false),
                    projects = table.Column<int>(type: "integer", nullable: false),
                    tasks = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usage_counts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_usage_counts_day_user_id",
                table: "usage_counts",
                columns: new[] { "day", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_usage_counts_user_id_day",
                table: "usage_counts",
                columns: new[] { "user_id", "day" });

            // A role that has another name or other permissions by now stays as it is
            migrationBuilder.Sql("""
                insert into roles (id, name, permission_names, created_on_utc, updated_on_utc)
                    select 'reporting', 'Reporting', array['ViewReports'], now(), now() where not exists (select 1 from roles where lower(name) = 'reporting');
                update roles set permission_names = permission_names || array['ViewReports', 'ViewAccountUsage']
                    where id = 'support' and permission_names = array['ViewAccounts', 'ManageAccounts'];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "usage_counts");
        }
    }
}
