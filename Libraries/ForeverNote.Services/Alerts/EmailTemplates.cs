using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Common;
using ForeverNote.Core.Domain.Messages;
using Ganss.Xss;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ForeverNote.Services.Alerts
{
    /// <param name="Name">In a text it has braces around it, like {Link}</param>
    /// <param name="Example">For the preview</param>
    /// <param name="IsRequired">Whether the email is useless or unfair without it</param>
    public record EmailPlaceholder(string Name, string Description, string Example, bool IsRequired = false);

    /// <param name="Body">HTML when <paramref name="IsHtml"/>, and otherwise text</param>
    public record EmailContent(string Subject, string Body, bool IsHtml);

    /// <summary>
    /// The subjects and texts of all emails. They are only in the table message_templates: a migration put them there, and an
    /// administrator can change them. A new kind of email needs a migration that adds its row.
    /// </summary>
    public class EmailTemplates
    {
        public const string APP_NAME = "AppName";
        public const int MAX_SUBJECT = 200;
        public const int MAX_BODY = 200_000;

        private static readonly EmailPlaceholder _appName = new(APP_NAME, "The name of the app", null);

        private static readonly Dictionary<QueuedEmailKind, EmailPlaceholder[]> _placeholders = new()
        {
            [QueuedEmailKind.Alert] =
            [
                new("Message", "What the user wrote with the alert. Can be empty.", "Call the dentist", true),
                new("NoteTitle", "The title of the note", "Appointments"),
                new("Time", "When it went off, and how often it does", "Monday, March 1, 2027 at 9:00 AM (every week)"),
            ],
            [QueuedEmailKind.PasswordReset] =
            [
                new("Link", "The page to choose a new password", "https://notes.example.com/reset-password/example", true),
                new("Minutes", "How long the link works", "60"),
                GetEmail("The address of the account"),
            ],
            [QueuedEmailKind.Invitation] =
            [
                new("Link", "The page to make an account", "https://notes.example.com/invitation/example", true),
                new("InvitedBy", "The address of who invites", "friend@example.com"),
                new("Days", "How long the link works", "7"),
                GetEmail("The address of who is invited"),
            ],
            [QueuedEmailKind.Registration] =
            [
                new("Link", "The page to make the account", "https://notes.example.com/invitation/example", true),
                new("Hours", "How long the link works", "24"),
                GetEmail("The address that someone registered with"),
            ],
            [QueuedEmailKind.ExistingAccount] = [GetLogin(), GetEmail("The address that someone registered with")],
            [QueuedEmailKind.ApprovalAsked] =
            [
                new("Link", "The Accounts page", "https://notes.example.com/settings/accounts", true),
                GetEmail("The address of the new account"),
            ],
            [QueuedEmailKind.Approved] = [GetLogin(), GetEmail("The address of the account")],
            [QueuedEmailKind.Inactivity] =
            [
                GetLogin(),
                new("DeleteDate", "The day that the account is deleted", "1 July 2027", true),
                new("LastUsedDate", "The day that the account was last used", "1 December 2026"),
                new("Weeks", "How many weeks there are between these emails", "2"),
                GetEmail("The address of the account"),
            ],
            [QueuedEmailKind.Test] = [],
        };

        private static readonly HtmlSanitizer _sanitizer = CreateSanitizer();

        private readonly IRepository<MessageTemplate> _repository;
        private readonly NoteAppSettings _noteAppSettings;

        public EmailTemplates(IRepository<MessageTemplate> repository, NoteAppSettings noteAppSettings)
        {
            _repository = repository;
            _noteAppSettings = noteAppSettings;
        }

        private static EmailPlaceholder GetEmail(string description) => new("Email", description, "someone@example.com");

        private static EmailPlaceholder GetLogin() => new("Link", "The login page", "https://notes.example.com/login", true);

        private static HtmlSanitizer CreateSanitizer()
        {
            // Emails need more than notes, like tables and images, but nothing that a mail program doesn't show anyway
            var sanitizer = new HtmlSanitizer();
            sanitizer.AllowedTags.ExceptWith(["form", "input", "button", "select", "textarea", "option", "optgroup", "fieldset", "label", "legend", "datalist", "output", "keygen", "menu", "menuitem"]);
            sanitizer.AllowedSchemes.UnionWith(["mailto", "tel"]);
            return sanitizer;
        }

        /// <summary>
        /// What can be in the text of these emails, between braces
        /// </summary>
        public static IReadOnlyList<EmailPlaceholder> GetPlaceholders(QueuedEmailKind kind) => [.. _placeholders.GetValueOrDefault(kind, []), _appName];

        public IList<MessageTemplate> GetAll() => _repository.Table.Where(x => x.Kind != QueuedEmailKind.Other).ToList().OrderBy(x => x.Kind).ToList();

        public MessageTemplate Get(QueuedEmailKind kind) => kind == QueuedEmailKind.Other ? null : _repository.Table.FirstOrDefault(x => x.Kind == kind);

        /// <summary>
        /// Only what is harmless, and with the links that the editor made of {Link} repaired
        /// </summary>
        public static EmailContent Clean(EmailContent content)
        {
            // Postgres text can't contain \0
            var body = (content.Body ?? "").Replace("\0", "").Replace("\r\n", "\n");
            if (content.IsHtml)
            {
                body = Regex.Replace(body, @"href=""(?:https?://)?(?:\{|%7B)([A-Za-z]+)(?:\}|%7D)/?""", @"href=""{$1}""", RegexOptions.IgnoreCase);
                body = _sanitizer.Sanitize(body);
            }
            return new((content.Subject ?? "").Replace("\0", "").ReplaceLineEndings(" ").Trim(), body.Trim(), content.IsHtml);
        }

        /// <returns>What is wrong with a cleaned one, or null</returns>
        public static string GetError(QueuedEmailKind kind, EmailContent content)
        {
            if (content.Subject == "")
                return "Enter a subject.";
            if (content.Subject.Length > MAX_SUBJECT)
                return $"The subject can have {MAX_SUBJECT} characters at most.";
            if (content.Body.Length > MAX_BODY)
                return "The text is too long.";
            if ((content.IsHtml ? ToText(content.Body) : content.Body) == "")
                return "Enter a text.";

            var placeholders = GetPlaceholders(kind);
            var used = GetNames(content.Body);
            if (GetNames(content.Subject).Concat(used).FirstOrDefault(x => !placeholders.Any(y => Is(y, x))) is { } unknown)
                return $"{{{unknown}}} doesn't exist in this email.";
            if (placeholders.FirstOrDefault(x => x.IsRequired && !used.Any(y => Is(x, y))) is { } missing)
                return $"The text needs {{{missing.Name}}}: {char.ToLowerInvariant(missing.Description[0])}{missing.Description[1..].TrimEnd('.')}.";
            return null;

            static bool Is(EmailPlaceholder placeholder, string name) => placeholder.Name.Equals(name, StringComparison.OrdinalIgnoreCase);
        }

        private static List<string> GetNames(string text) => Regex.Matches(text, @"\{([A-Za-z]+)\}").Select(x => x.Groups[1].Value).ToList();

        /// <returns>What is wrong, or null when it is saved</returns>
        public async Task<string> Save(QueuedEmailKind kind, EmailContent content)
        {
            content = Clean(content);
            if (GetError(kind, content) is { } error)
                return error;
            await Update(kind, content);
            return null;
        }

        /// <summary>
        /// Back to the text that the app came with
        /// </summary>
        public Task Reset(MessageTemplate template) => Update(template.Kind, new(template.DefaultSubject, template.DefaultBody, false));

        private Task Update(QueuedEmailKind kind, EmailContent content)
        {
            return _repository.UpdateManyAsync(x => x.Kind == kind, UpdateBuilder<MessageTemplate>.Create()
                .Set(x => x.Subject, content.Subject).Set(x => x.Body, content.Body).Set(x => x.IsHtml, content.IsHtml).Set(x => x.UpdatedOnUtc, DateTime.UtcNow));
        }

        /// <param name="values">By the names of the placeholders. The name of the app is always there.</param>
        /// <returns>Null when the table doesn't have it</returns>
        public EmailContent Create(QueuedEmailKind kind, IReadOnlyDictionary<string, string> values)
        {
            return Get(kind) is { } template ? Fill(new(template.Subject, template.Body, template.IsHtml), values) : null;
        }

        /// <summary>
        /// With the examples instead of real values
        /// </summary>
        public EmailContent CreateExample(QueuedEmailKind kind, EmailContent content)
        {
            return Fill(content, GetPlaceholders(kind).Where(x => x.Example != null).ToDictionary(x => x.Name, x => x.Example));
        }

        private EmailContent Fill(EmailContent content, IReadOnlyDictionary<string, string> values)
        {
            var all = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase) { [APP_NAME] = _noteAppSettings.AppName };
            // A value can be written by anyone, like the title of a note. So it can't add HTML, and isn't searched for placeholders.
            return new(Replace(content.Subject, x => x),
                content.IsHtml ? Replace(content.Body, x => WebUtility.HtmlEncode(x).ReplaceLineEndings("<br>")) : Replace(content.Body, x => x).Trim() + "\n", content.IsHtml);

            string Replace(string text, Func<string, string> encode) =>
                Regex.Replace(text ?? "", @"\{([A-Za-z]+)\}", x => all.TryGetValue(x.Groups[1].Value, out var value) ? encode(value ?? "") : x.Value);
        }

        #region Text and HTML

        public static string ToHtml(string text)
        {
            var paragraphs = Regex.Split((text ?? "").ReplaceLineEndings("\n").Trim(), @"\n\s*\n").Where(x => x != "")
                .Select(x => $"<p>{WebUtility.HtmlEncode(x).Replace("\n", "<br>")}</p>");
            return Regex.Replace(string.Concat(paragraphs), @"\{Link\}", "<a href=\"{Link}\">{Link}</a>", RegexOptions.IgnoreCase);
        }

        private static readonly string[] _paragraphs = ["p", "h1", "h2", "h3", "h4", "h5", "h6", "ul", "ol", "table", "blockquote", "pre", "hr"];
        private static readonly string[] _lines = ["div", "li", "tr", "section", "header", "footer", "center"];

        /// <summary>
        /// For mail programs that don't show HTML. The addresses of links stay.
        /// </summary>
        public static string ToText(string html)
        {
            var text = new StringBuilder();
            Add(new HtmlParser().ParseDocument(html ?? "").Body);
            var lines = text.ToString().Split('\n').Select(x => Regex.Replace(x, " {2,}", " ").Trim());
            return Regex.Replace(string.Join('\n', lines), @"\n{3,}", "\n\n").Trim();

            void Add(INode node)
            {
                if (node is IText words)
                {
                    _ = text.Append(Regex.Replace(words.Data, @"\s+", " "));
                    return;
                }
                if (node is not IElement element || element.LocalName is "style" or "script" or "title")
                    return;
                var space = _paragraphs.Contains(element.LocalName) ? "\n\n" : _lines.Contains(element.LocalName) || element.LocalName == "br" ? "\n" : "";
                _ = text.Append(space);
                if (element.LocalName == "br")
                    return;
                if (element.LocalName == "li")
                    _ = text.Append("- ");
                if (element.LocalName == "img")
                    _ = text.Append(element.GetAttribute("alt"));
                foreach (var child in element.ChildNodes)
                    Add(child);
                if (element.LocalName is "td" or "th")
                    _ = text.Append(' ');
                if (element.LocalName == "a" && element.GetAttribute("href") is { Length: > 0 } link && !link.StartsWith('#')
                    && element.TextContent.Trim() != link && $"mailto:{element.TextContent.Trim()}" != link)
                {
                    _ = text.Append($" ({link})");
                }
                _ = text.Append(space);
            }
        }

        #endregion
    }
}
