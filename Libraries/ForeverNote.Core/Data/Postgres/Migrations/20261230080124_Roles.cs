using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "role_ids",
                table: "users",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.CreateTable(
                name: "access_log_entries",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    user_email = table.Column<string>(type: "text", nullable: true),
                    action = table.Column<string>(type: "text", nullable: true),
                    about = table.Column<string>(type: "text", nullable: true),
                    about_user_id = table.Column<string>(type: "text", nullable: true),
                    details = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_access_log_entries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    permission_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_access_log_entries_created_on_utc",
                table: "access_log_entries",
                column: "created_on_utc");

            // The ids of the first two are in the Role class. Everyone who could invite still can.
            migrationBuilder.Sql("""
                insert into roles (id, name, permission_names, created_on_utc, updated_on_utc) values
                    ('administrator', 'Administrator', '{}', now(), now()),
                    ('user', 'User', case when exists (select 1 from settings where name = 'registrationsettings' and (metadata::jsonb ->> 'EveryoneCanInvite')::boolean)
                        then array['InviteOthers'] else '{}' end, now(), now()),
                    ('support', 'Support', array['ViewAccounts', 'ManageAccounts'], now(), now()),
                    ('inviter', 'Inviter', array['InviteOthers'], now(), now());

                update users set role_ids = array_remove(array[case when is_admin then 'administrator' end, case when can_invite then 'inviter' end], null)
                where is_admin or can_invite;
                """);

            migrationBuilder.DropColumn(
                name: "can_invite",
                table: "users");

            migrationBuilder.DropColumn(
                name: "is_admin",
                table: "users");

            // Also not by a mistake in the app. A backup can still be restored: that only adds rows.
            migrationBuilder.Sql("""
                create function refuse_access_log_change() returns trigger language plpgsql as $$
                begin
                    raise exception 'The access log can''t be changed.';
                end $$;
                create trigger access_log_only_grows before update or delete or truncate on access_log_entries
                    for each statement execute function refuse_access_log_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "access_log_entries");

            migrationBuilder.Sql("drop function refuse_access_log_change()");

            migrationBuilder.AddColumn<bool>(
                name: "can_invite",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_admin",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("update users set is_admin = 'administrator' = any(role_ids), can_invite = 'inviter' = any(role_ids)");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropColumn(
                name: "role_ids",
                table: "users");
        }
    }
}
