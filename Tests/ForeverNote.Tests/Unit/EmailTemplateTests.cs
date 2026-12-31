using ForeverNote.Core.Domain.Messages;
using ForeverNote.Services.Alerts;

namespace ForeverNote.Tests.Unit;

public class EmailTemplateTests
{
    [Theory]
    [InlineData("<p>Hi</p><p><br></p><p>a<br>b</p>", "Hi\n\na\nb")]
    [InlineData("<p>Open <a href=\"https://x.example\">this</a> or <a href=\"https://y.example\">https://y.example</a></p>", "Open this (https://x.example) or https://y.example")]
    [InlineData("<h1>T</h1>\n<ul>\n<li>one</li>\n<li>two &amp; 3</li>\n</ul><table><tbody><tr><td>a</td><td>b</td></tr></tbody></table>", "T\n\n- one\n\n- two & 3\n\na b")]
    [InlineData("<p><a href=\"mailto:a@example.com\">a@example.com</a><img src=\"https://x.example/i.png\" alt=\"logo\"></p>", "a@example.comlogo")]
    public void Html_to_text(string html, string text) => Assert.Equal(text, EmailTemplates.ToText(html));

    [Fact]
    public void Text_to_html_and_back()
    {
        const string TEXT = "1 < 2 & {AppName}\nnext\n\n{Link}";
        var html = EmailTemplates.ToHtml(TEXT);
        Assert.Equal("<p>1 &lt; 2 &amp; {AppName}<br>next</p><p><a href=\"{Link}\">{Link}</a></p>", html);
        Assert.Equal(TEXT, EmailTemplates.ToText(html));
    }

    [Theory]
    [InlineData("<p onclick=\"x()\">a<script>x()</script></p>", "<p>a</p>")]
    [InlineData("<form><input>a</form><a href=\"javascript:x()\">b</a>", "<a>b</a>")]
    [InlineData("<a href=\"http://{Link}\">b</a>", "<a href=\"{Link}\">b</a>")]
    [InlineData("<a href=\"https://%7BLink%7D/\">b</a>", "<a href=\"{Link}\">b</a>")]
    [InlineData("<a href=\"{Link}\" style=\"color: red\">b</a>", "<a href=\"{Link}\" style=\"color: rgba(255, 0, 0, 1)\">b</a>")]
    public void Only_harmless_html(string html, string expected) => Assert.Equal(expected, EmailTemplates.Clean(new("s", html, true)).Body);

    [Theory]
    [InlineData("s", "no link", false, "needs {Link}")]
    [InlineData("{Link}", "only in the subject", false, "needs {Link}")]
    [InlineData("s", "{Link} {Foo}", false, "{Foo} doesn't exist")]
    [InlineData("{DeleteDate}", "{Link}", false, "{DeleteDate} doesn't exist")]
    [InlineData(" ", "{Link}", false, "subject")]
    [InlineData("s", "<p><br></p>", true, "Enter a text")]
    [InlineData("s", "<p>{<b>Link</b>}</p>", true, "needs {Link}")]
    [InlineData("{AppName}", "{link}", false, null)]
    [InlineData("s", "<a href=\"{Link}\">Open</a>", true, null)]
    public void What_a_text_needs(string subject, string body, bool isHtml, string? error)
    {
        var actual = EmailTemplates.GetError(QueuedEmailKind.PasswordReset, EmailTemplates.Clean(new(subject, body, isHtml)));
        if (error == null)
            Assert.Null(actual);
        else
            Assert.Contains(error, actual);
    }
}
