using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class EmailTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_html",
                table: "queued_emails",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "default_body",
                table: "message_templates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_subject",
                table: "message_templates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_html",
                table: "message_templates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "kind",
                table: "message_templates",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // The texts of the emails, which were in the code before. The numbers are of QueuedEmailKind.
            migrationBuilder.Sql("""
                insert into message_templates (id, kind, name, subject, body, default_subject, default_body, is_html, is_active, delay_period_id, created_on_utc, updated_on_utc)
                select 'email-' || kind, kind, name, subject, body, subject, body, false, true, 0, now(), now() from (values
                    (1, 'Alert of a note', 'Alert: {NoteTitle}', E'{Message}\n\n{Time}'),
                    (2, 'Link for a new password', 'A new password for {AppName}', E'Open this link to choose a new password. It works once, for {Minutes} minutes.\n\n{Link}\n\nIf you didn''t ask for it, you don''t have to do anything. Your password stays the same.'),
                    (3, 'Invitation', '{InvitedBy} invites you to {AppName}', E'{InvitedBy} invites you to try {AppName}, an app for notes and tasks. What you write there is only for you.\n\nOpen this link to choose a password. It works for {Days} days.\n\n{Link}\n\nIf you don''t want an account, you don''t have to do anything.'),
                    (4, 'Registering', 'Your account at {AppName}', E'Open this link to choose a password. It works for {Hours} hours.\n\n{Link}\n\nIf you didn''t register, you don''t have to do anything.'),
                    (5, 'Someone waits for approval', '{Email} wants to use {AppName}', E'Approve or decline it at {Link}'),
                    (6, 'Account approved', 'You can use {AppName} now', E'Your account was approved. Sign in at {Link}'),
                    (7, 'Inactive account', 'Your account at {AppName} will be deleted on {DeleteDate}', E'You haven''t used {AppName} since {LastUsedDate}. Your account {Email} and all data in it will be deleted on {DeleteDate}: your notes, notebooks, projects, tasks and files. That can''t be undone.\n\nTo keep your account, sign in before that day:\n\n{Link}\n\nIf you don''t want to keep it, you don''t have to do anything. Until then you get this email every {Weeks} weeks.'),
                    (8, 'Registering with an address that has an account', 'You have an account at {AppName}', E'Someone, probably you, wanted to register with this address. There is already an account with it. Sign in at {Link}\n\nIf it wasn''t you, you don''t have to do anything.'),
                    (9, 'Test', 'Test of {AppName}', E'Your alerts can be emailed to you.')
                ) x (kind, name, subject, body);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("delete from message_templates where kind > 0");

            migrationBuilder.DropColumn(
                name: "is_html",
                table: "queued_emails");

            migrationBuilder.DropColumn(
                name: "default_body",
                table: "message_templates");

            migrationBuilder.DropColumn(
                name: "default_subject",
                table: "message_templates");

            migrationBuilder.DropColumn(
                name: "is_html",
                table: "message_templates");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "message_templates");
        }
    }
}
