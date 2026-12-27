using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using ForeverNote.Core.Domain.Notes;
using Ganss.Xss;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ForeverNote.Services.Notes
{
    /// <summary>
    /// The text of a note is plain text or, once it was changed in the editor, HTML
    /// </summary>
    public static class NoteBody
    {
        // Also in note-editor.js, which cleans what is pasted
        private static readonly string[] _tags =
        {
            "p", "div", "br", "hr", "span", "font", "b", "strong", "i", "em", "u", "s", "strike", "del", "sub", "sup",
            "h1", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre", "code", "ul", "ol", "li", "a",
            "table", "thead", "tbody", "tfoot", "tr", "th", "td",
        };
        private static readonly string[] _attributes = { "href", "target", "rel", "style", "color", "colspan", "rowspan", "start", "class" };
        // A checklist is a <ul class="checklist"> with <li class="checked"> for what is done. The lists in it are part of it.
        private static readonly string[] _classes = { "checklist", "checked" };
        private static readonly string[] _styles =
        {
            "color", "background-color", "font-weight", "font-style", "text-decoration", "text-decoration-line", "text-align", "margin-left",
        };
        private static readonly string[] _schemes = { "http", "https", "mailto", "tel" };
        // Their content isn't text
        private static readonly string[] _tagsWithoutText = { "script", "style", "noscript", "template", "iframe", "object", "svg", "math", "title", "textarea", "select" };
        private static readonly string[] _blocks =
        {
            "p", "div", "hr", "h1", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre", "ul", "ol", "li", "table", "tr",
        };

        private static readonly HtmlSanitizer _sanitizer = CreateSanitizer();

        private static HtmlSanitizer CreateSanitizer()
        {
            var sanitizer = new HtmlSanitizer { KeepChildNodes = true };
            Replace(sanitizer.AllowedTags, _tags);
            Replace(sanitizer.AllowedAttributes, _attributes);
            Replace(sanitizer.AllowedClasses, _classes);
            Replace(sanitizer.AllowedCssProperties, _styles);
            Replace(sanitizer.AllowedSchemes, _schemes);
            sanitizer.AllowedAtRules.Clear();
            sanitizer.RemovingTag += (_, e) =>
            {
                if (_tagsWithoutText.Contains(e.Tag.LocalName))
                    e.Tag.InnerHtml = "";
            };
            sanitizer.PostProcessNode += (_, e) =>
            {
                if (e.Node is IElement { LocalName: "a" } link)
                {
                    link.SetAttribute("target", "_blank");
                    link.SetAttribute("rel", "noopener noreferrer");
                }
            };
            return sanitizer;

            static void Replace(ISet<string> set, string[] values)
            {
                set.Clear();
                set.UnionWith(values);
            }
        }

        /// <summary>
        /// Make a note ready to be stored: only harmless HTML, and its text for searching
        /// </summary>
        public static void Prepare(Note note)
        {
            // Postgres text can't contain \0
            note.Body = note.Body?.Replace("\0", "");
            note.BodyText = null;
            if (!note.BodyIsHtml || note.Body == null)
                return;

            var document = _sanitizer.SanitizeDom(note.Body);
            note.Body = document.Body.InnerHtml;
            note.BodyText = GetText(document.Body);
        }

        /// <summary>
        /// The note's text as HTML that is safe to show
        /// </summary>
        public static string ToHtml(Note note)
        {
            if (string.IsNullOrEmpty(note?.Body))
                return "";

            // Again, because not everything in the database went through Prepare
            if (note.BodyIsHtml)
                return _sanitizer.Sanitize(note.Body);

            var lines = note.Body.Replace("\r\n", "\n").Split('\n', '\r');
            return string.Concat(lines.Select(line => line.Trim() == ""
                ? "<p><br></p>"
                : $"<p>{KeepSpaces(WebUtility.HtmlEncode(line.Replace("\t", "    ")))}</p>"));
        }

        /// <summary>
        /// The items of the checklists in a note that have text
        /// </summary>
        public static IList<NoteTask> GetTasks(string html)
        {
            return GetCheckItems(new HtmlParser().ParseDocument(html ?? ""))
                .Select((item, index) => new NoteTask
                {
                    Index = index,
                    Text = GetItemText(item),
                    Parents = string.Join(" / ", item.Ancestors<IElement>().Where(IsCheckItem).Reverse().Select(GetItemText).Where(x => x != "")),
                    IsDone = item.ClassList.Contains("checked"),
                })
                .Where(x => x.Text != "")
                .ToList();
        }

        /// <summary>
        /// Checks or unchecks an item of a checklist. The note may have changed since the item was shown, so its text has to match.
        /// </summary>
        /// <returns>False when the item can't be found anymore</returns>
        public static bool SetTaskDone(Note note, int index, string text, bool isDone)
        {
            if (!note.BodyIsHtml)
                return false;

            var document = new HtmlParser().ParseDocument(note.Body ?? "");
            var items = GetCheckItems(document);
            text = JoinWords(text);
            var item = items.ElementAtOrDefault(index);
            if (item == null || JoinWords(GetItemText(item)) != text)
            {
                // It moved, but it is still clear which one it is
                var matches = items.Where(x => JoinWords(GetItemText(x)) == text).ToList();
                if (text == "" || matches.Count != 1)
                    return false;
                item = matches[0];
            }

            if (isDone)
                item.ClassList.Add("checked");
            else
                item.ClassList.Remove("checked");
            if (item.ClassName == "")
                item.RemoveAttribute("class");
            note.Body = document.Body.InnerHtml;
            return true;
        }

        private static List<IElement> GetCheckItems(IHtmlDocument document)
        {
            return document.QuerySelectorAll(".checklist li").Where(IsCheckItem).ToList();
        }

        private static bool IsCheckItem(IElement element)
        {
            return element.LocalName == "li" && element.ParentElement?.LocalName == "ul" && element.Closest("ul.checklist") != null;
        }

        private static string GetItemText(IElement item)
        {
            var copy = (IElement)item.Clone();
            foreach (var list in copy.QuerySelectorAll("ul, ol").ToList())
                list.Remove();
            return GetText(copy);
        }

        private static string JoinWords(string text)
        {
            return string.Join(' ', (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }

        // HTML shows several spaces as one, and none at the start of a line
        private static string KeepSpaces(string line)
        {
            line = line.Replace("  ", "&nbsp; ");
            return line.StartsWith(' ') ? "&nbsp;" + line[1..] : line;
        }

        private static string GetText(INode root)
        {
            var text = new StringBuilder();
            Append(root);
            return Regex.Replace(text.ToString().Replace('\u00a0', ' '), "\n{3,}", "\n\n").Trim();

            void Append(INode node)
            {
                foreach (var child in node.ChildNodes)
                {
                    if (child is IText t)
                        text.Append(t.Data);
                    if (child is not IElement element)
                        continue;

                    var isBlock = _blocks.Contains(element.LocalName);
                    if (element.LocalName == "br" || isBlock && text.Length > 0 && text[^1] != '\n')
                        text.Append('\n');
                    if (IsCheckItem(element))
                        text.Append(element.ClassList.Contains("checked") ? "\u2611 " : "\u2610 ");
                    Append(element);
                    if (isBlock && text.Length > 0 && text[^1] != '\n')
                        text.Append('\n');
                    else if (element.LocalName is "td" or "th")
                        text.Append(' ');
                }
            }
        }
    }
}
