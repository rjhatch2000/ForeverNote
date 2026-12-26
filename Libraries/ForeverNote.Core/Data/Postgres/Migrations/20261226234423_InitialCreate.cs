using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverNote.Core.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "activity_log_types",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    system_keyword = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "text", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_log_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "activity_logs",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    activity_log_type_id = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    ip_address = table.Column<string>(type: "text", nullable: true),
                    entity_key_id = table.Column<string>(type: "text", nullable: true),
                    comment = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "downloads",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    download_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    use_download_url = table.Column<bool>(type: "boolean", nullable: false),
                    download_url = table.Column<string>(type: "text", nullable: true),
                    download_object_id = table.Column<string>(type: "text", nullable: true),
                    content_type = table.Column<string>(type: "text", nullable: true),
                    filename = table.Column<string>(type: "text", nullable: true),
                    extension = table.Column<string>(type: "text", nullable: true),
                    reference_id = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_downloads", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "email_accounts",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    email = table.Column<string>(type: "text", nullable: true),
                    display_name = table.Column<string>(type: "text", nullable: true),
                    host = table.Column<string>(type: "text", nullable: true),
                    port = table.Column<int>(type: "integer", nullable: false),
                    username = table.Column<string>(type: "text", nullable: true),
                    password = table.Column<string>(type: "text", nullable: true),
                    use_server_certificate_validation = table.Column<bool>(type: "boolean", nullable: false),
                    secure_socket_options_id = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_email_accounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "external_authentication_records",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    email = table.Column<string>(type: "text", nullable: true),
                    external_identifier = table.Column<string>(type: "text", nullable: true),
                    external_display_identifier = table.Column<string>(type: "text", nullable: true),
                    oauth_token = table.Column<string>(type: "text", nullable: true),
                    oauth_access_token = table.Column<string>(type: "text", nullable: true),
                    provider_system_name = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_external_authentication_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "forever_note_database_versions",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_forever_note_database_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "forever_note_versions",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    data_base_version = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_forever_note_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "interactive_forms",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    body = table.Column<string>(type: "text", nullable: true),
                    email_account_id = table.Column<string>(type: "text", nullable: true),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    form_attributes = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_interactive_forms", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "languages",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    language_culture = table.Column<string>(type: "text", nullable: true),
                    unique_seo_code = table.Column<string>(type: "text", nullable: true),
                    flag_image_file_name = table.Column<string>(type: "text", nullable: true),
                    rtl = table.Column<bool>(type: "boolean", nullable: false),
                    published = table.Column<bool>(type: "boolean", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_languages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "locale_string_resources",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    language_id = table.Column<string>(type: "text", nullable: true),
                    resource_name = table.Column<string>(type: "text", nullable: true),
                    resource_value = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_locale_string_resources", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "logs",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    log_level_id = table.Column<int>(type: "integer", nullable: false),
                    short_message = table.Column<string>(type: "text", nullable: true),
                    full_message = table.Column<string>(type: "text", nullable: true),
                    ip_address = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    page_url = table.Column<string>(type: "text", nullable: true),
                    referrer_url = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "message_templates",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    bcc_email_addresses = table.Column<string>(type: "text", nullable: true),
                    subject = table.Column<string>(type: "text", nullable: true),
                    body = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    delay_before_send = table.Column<int>(type: "integer", nullable: true),
                    delay_period_id = table.Column<int>(type: "integer", nullable: false),
                    attached_download_id = table.Column<string>(type: "text", nullable: true),
                    email_account_id = table.Column<string>(type: "text", nullable: true),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_message_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "migration_dbs",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    identity = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    version = table.Column<string>(type: "text", nullable: true),
                    install_app = table.Column<bool>(type: "boolean", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_migration_dbs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "note_tags",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    count = table.Column<int>(type: "integer", nullable: false),
                    note_id = table.Column<string>(type: "text", nullable: true),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_note_tags", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notebooks",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    parent_notebook_id = table.Column<string>(type: "text", nullable: true),
                    picture_id = table.Column<string>(type: "text", nullable: true),
                    page_size = table.Column<int>(type: "integer", nullable: false),
                    pinned = table.Column<bool>(type: "boolean", nullable: false),
                    navigation_expanded = table.Column<bool>(type: "boolean", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    icon = table.Column<string>(type: "text", nullable: true),
                    default_sort = table.Column<int>(type: "integer", nullable: false),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notebooks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notes",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    notebook_id = table.Column<string>(type: "text", nullable: true),
                    title = table.Column<string>(type: "text", nullable: true),
                    body = table.Column<string>(type: "text", nullable: true),
                    admin_comment = table.Column<string>(type: "text", nullable: true),
                    show_on_home_page = table.Column<bool>(type: "boolean", nullable: false),
                    last_viewed_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    subject_to_acl = table.Column<bool>(type: "boolean", nullable: false),
                    user_roles = table.Column<string[]>(type: "text[]", nullable: true),
                    external_id = table.Column<string>(type: "text", nullable: true),
                    is_recurring = table.Column<bool>(type: "boolean", nullable: false),
                    recurring_cycle_length = table.Column<int>(type: "integer", nullable: false),
                    recurring_cycle_period_id = table.Column<int>(type: "integer", nullable: false),
                    recurring_total_cycles = table.Column<int>(type: "integer", nullable: false),
                    inc_both_date = table.Column<bool>(type: "boolean", nullable: false),
                    interval = table.Column<int>(type: "integer", nullable: false),
                    interval_unit_id = table.Column<int>(type: "integer", nullable: false),
                    delivery_date_id = table.Column<string>(type: "text", nullable: true),
                    allow_back_in_stock_subscriptions = table.Column<bool>(type: "boolean", nullable: false),
                    unit_id = table.Column<string>(type: "text", nullable: true),
                    mark_as_new = table.Column<bool>(type: "boolean", nullable: false),
                    mark_as_new_start_date_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    mark_as_new_end_date_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    display_order_notebook = table.Column<int>(type: "integer", nullable: false),
                    viewed = table.Column<long>(type: "bigint", nullable: false),
                    on_sale = table.Column<int>(type: "integer", nullable: false),
                    flag = table.Column<string>(type: "text", nullable: true),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    note_notebooks = table.Column<string>(type: "jsonb", nullable: true),
                    note_pictures = table.Column<string>(type: "jsonb", nullable: true),
                    note_tags = table.Column<string[]>(type: "text[]", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pictures",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    picture_binary = table.Column<byte[]>(type: "bytea", nullable: true),
                    reference = table.Column<int>(type: "integer", nullable: false),
                    object_id = table.Column<string>(type: "text", nullable: true),
                    mime_type = table.Column<string>(type: "text", nullable: true),
                    seo_filename = table.Column<string>(type: "text", nullable: true),
                    alt_attribute = table.Column<string>(type: "text", nullable: true),
                    title_attribute = table.Column<string>(type: "text", nullable: true),
                    style = table.Column<string>(type: "text", nullable: true),
                    extra_field = table.Column<string>(type: "text", nullable: true),
                    is_new = table.Column<bool>(type: "boolean", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pictures", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "push_messages",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: true),
                    text = table.Column<string>(type: "text", nullable: true),
                    sent_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    number_of_receivers = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_push_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "push_registrations",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    allowed = table.Column<bool>(type: "boolean", nullable: false),
                    token = table.Column<string>(type: "text", nullable: true),
                    registered_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_push_registrations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "queued_emails",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    priority_id = table.Column<int>(type: "integer", nullable: false),
                    from = table.Column<string>(type: "text", nullable: true),
                    from_name = table.Column<string>(type: "text", nullable: true),
                    to = table.Column<string>(type: "text", nullable: true),
                    to_name = table.Column<string>(type: "text", nullable: true),
                    reply_to = table.Column<string>(type: "text", nullable: true),
                    reply_to_name = table.Column<string>(type: "text", nullable: true),
                    cc = table.Column<string>(type: "text", nullable: true),
                    bcc = table.Column<string>(type: "text", nullable: true),
                    subject = table.Column<string>(type: "text", nullable: true),
                    body = table.Column<string>(type: "text", nullable: true),
                    attachment_file_path = table.Column<string>(type: "text", nullable: true),
                    attachment_file_name = table.Column<string>(type: "text", nullable: true),
                    attached_downloads = table.Column<string[]>(type: "text[]", nullable: true),
                    dont_send_before_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    sent_tries = table.Column<int>(type: "integer", nullable: false),
                    sent_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    email_account_id = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_queued_emails", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "recently_viewed_notes",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    note_id = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recently_viewed_notes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "return_request_actions",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_return_request_actions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "schedule_tasks",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    schedule_task_name = table.Column<string>(type: "text", nullable: true),
                    type = table.Column<string>(type: "text", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    stop_on_error = table.Column<bool>(type: "boolean", nullable: false),
                    last_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_non_success_end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_success_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    leased_by_machine_name = table.Column<string>(type: "text", nullable: true),
                    leased_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    time_interval = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_tasks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "search_terms",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    keyword = table.Column<string>(type: "text", nullable: true),
                    count = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_search_terms", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    metadata = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "stored_files",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    filename = table.Column<string>(type: "text", nullable: true),
                    content = table.Column<byte[]>(type: "bytea", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stored_files", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "translation_resources",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    language_id = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "text", nullable: true),
                    value = table.Column<string>(type: "text", nullable: true),
                    area = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_translation_resources", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_action_histories",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_action_id = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    create_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_action_histories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_action_types",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    system_keyword = table.Column<string>(type: "text", nullable: true),
                    name = table.Column<string>(type: "text", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    condition_type = table.Column<int[]>(type: "integer[]", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_action_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_actions",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    action_type_id = table.Column<string>(type: "text", nullable: true),
                    condition_id = table.Column<int>(type: "integer", nullable: false),
                    reaction_type_id = table.Column<int>(type: "integer", nullable: false),
                    banner_id = table.Column<string>(type: "text", nullable: true),
                    interactive_form_id = table.Column<string>(type: "text", nullable: true),
                    message_template_id = table.Column<string>(type: "text", nullable: true),
                    user_role_id = table.Column<string>(type: "text", nullable: true),
                    user_tag_id = table.Column<string>(type: "text", nullable: true),
                    start_date_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    conditions = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_actions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_apis",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    email = table.Column<string>(type: "text", nullable: true),
                    password = table.Column<string>(type: "text", nullable: true),
                    private_key = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_apis", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_attributes",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    attribute_control_type_id = table.Column<int>(type: "integer", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    locales = table.Column<string>(type: "jsonb", nullable: true),
                    user_attribute_values = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_attributes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_history_passwords",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    password = table.Column<string>(type: "text", nullable: true),
                    password_format_id = table.Column<int>(type: "integer", nullable: false),
                    password_salt = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_history_passwords", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_reminder_histories",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_reminder_id = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<string>(type: "text", nullable: true),
                    reminder_rule_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    levels = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_reminder_histories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_reminders",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    start_date_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date_time_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_update_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    allow_renew = table.Column<bool>(type: "boolean", nullable: false),
                    renewed_day = table.Column<int>(type: "integer", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    condition_id = table.Column<int>(type: "integer", nullable: false),
                    reminder_rule_id = table.Column<int>(type: "integer", nullable: false),
                    conditions = table.Column<string>(type: "jsonb", nullable: true),
                    levels = table.Column<string>(type: "jsonb", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_reminders", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_tag_notes",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_tag_id = table.Column<string>(type: "text", nullable: true),
                    note_id = table.Column<string>(type: "text", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_tag_notes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_tags",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_tags", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false),
                    user_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    username = table.Column<string>(type: "text", nullable: true),
                    email = table.Column<string>(type: "text", nullable: true),
                    first_name = table.Column<string>(type: "text", nullable: true),
                    last_name = table.Column<string>(type: "text", nullable: true),
                    password = table.Column<string>(type: "text", nullable: true),
                    password_format_id = table.Column<int>(type: "integer", nullable: false),
                    password_salt = table.Column<string>(type: "text", nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_system_account = table.Column<bool>(type: "boolean", nullable: false),
                    failed_login_attempts = table.Column<int>(type: "integer", nullable: false),
                    cannot_login_until_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    system_name = table.Column<string>(type: "text", nullable: true),
                    last_ip_address = table.Column<string>(type: "text", nullable: true),
                    url_referrer = table.Column<string>(type: "text", nullable: true),
                    last_login_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_activity_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    password_change_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    two_factor_secret_key = table.Column<string>(type: "text", nullable: true),
                    two_factor_valid_code = table.Column<string>(type: "text", nullable: true),
                    two_factor_code_valid_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    password_token = table.Column<string>(type: "text", nullable: true),
                    user_tags = table.Column<string[]>(type: "text[]", nullable: true),
                    created_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_on_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    generic_attributes = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_activity_logs_created_on_utc",
                table: "activity_logs",
                column: "created_on_utc");

            migrationBuilder.CreateIndex(
                name: "IX_logs_created_on_utc",
                table: "logs",
                column: "created_on_utc");

            migrationBuilder.CreateIndex(
                name: "IX_note_tags_name",
                table: "note_tags",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "IX_notebooks_parent_notebook_id_display_order",
                table: "notebooks",
                columns: new[] { "parent_notebook_id", "display_order" });

            migrationBuilder.CreateIndex(
                name: "IX_notes_notebook_id_is_deleted",
                table: "notes",
                columns: new[] { "notebook_id", "is_deleted" });

            migrationBuilder.CreateIndex(
                name: "IX_settings_name",
                table: "settings",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "IX_translation_resources_language_id_name",
                table: "translation_resources",
                columns: new[] { "language_id", "name" });

            migrationBuilder.CreateIndex(
                name: "IX_user_history_passwords_user_id_created_on_utc",
                table: "user_history_passwords",
                columns: new[] { "user_id", "created_on_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_users_email",
                table: "users",
                column: "email");

            migrationBuilder.CreateIndex(
                name: "IX_users_user_guid",
                table: "users",
                column: "user_guid");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_log_types");

            migrationBuilder.DropTable(
                name: "activity_logs");

            migrationBuilder.DropTable(
                name: "downloads");

            migrationBuilder.DropTable(
                name: "email_accounts");

            migrationBuilder.DropTable(
                name: "external_authentication_records");

            migrationBuilder.DropTable(
                name: "forever_note_database_versions");

            migrationBuilder.DropTable(
                name: "forever_note_versions");

            migrationBuilder.DropTable(
                name: "interactive_forms");

            migrationBuilder.DropTable(
                name: "languages");

            migrationBuilder.DropTable(
                name: "locale_string_resources");

            migrationBuilder.DropTable(
                name: "logs");

            migrationBuilder.DropTable(
                name: "message_templates");

            migrationBuilder.DropTable(
                name: "migration_dbs");

            migrationBuilder.DropTable(
                name: "note_tags");

            migrationBuilder.DropTable(
                name: "notebooks");

            migrationBuilder.DropTable(
                name: "notes");

            migrationBuilder.DropTable(
                name: "pictures");

            migrationBuilder.DropTable(
                name: "push_messages");

            migrationBuilder.DropTable(
                name: "push_registrations");

            migrationBuilder.DropTable(
                name: "queued_emails");

            migrationBuilder.DropTable(
                name: "recently_viewed_notes");

            migrationBuilder.DropTable(
                name: "return_request_actions");

            migrationBuilder.DropTable(
                name: "schedule_tasks");

            migrationBuilder.DropTable(
                name: "search_terms");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "stored_files");

            migrationBuilder.DropTable(
                name: "translation_resources");

            migrationBuilder.DropTable(
                name: "user_action_histories");

            migrationBuilder.DropTable(
                name: "user_action_types");

            migrationBuilder.DropTable(
                name: "user_actions");

            migrationBuilder.DropTable(
                name: "user_apis");

            migrationBuilder.DropTable(
                name: "user_attributes");

            migrationBuilder.DropTable(
                name: "user_history_passwords");

            migrationBuilder.DropTable(
                name: "user_reminder_histories");

            migrationBuilder.DropTable(
                name: "user_reminders");

            migrationBuilder.DropTable(
                name: "user_tag_notes");

            migrationBuilder.DropTable(
                name: "user_tags");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
