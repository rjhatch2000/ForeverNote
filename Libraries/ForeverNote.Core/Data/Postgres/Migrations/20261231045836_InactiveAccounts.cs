using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InactiveAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "inactivity_delete_on_utc",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "inactivity_emailed_on_utc",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            // It was never kept before this, so who does use the app can't be told from who doesn't. Everyone starts now.
            migrationBuilder.Sql("update users set last_activity_date_utc = now()");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "inactivity_delete_on_utc",
                table: "users");

            migrationBuilder.DropColumn(
                name: "inactivity_emailed_on_utc",
                table: "users");
        }
    }
}
