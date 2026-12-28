using ForeverNote.Core.Domain.Notes;
using ForeverNote.Services.Notes;

namespace ForeverNote.Tests.Unit;

public class NoteBodyTests
{
    private static Note Prepare(string html)
    {
        var note = new Note { Body = html, BodyIsHtml = true };
        NoteBody.Prepare(note);
        return note;
    }

    [Theory]
    [InlineData("<p>a<script>alert(1)</script>b</p>", "<p>ab</p>")]
    [InlineData("<p onclick=\"x()\">a</p>", "<p>a</p>")]
    [InlineData("<img src=x onerror=alert(1)>", "")]
    [InlineData("<iframe src=\"https://example.org\"></iframe>", "")]
    [InlineData("<p style=\"position:fixed;color:rgb(255, 0, 0)\">a</p>", "<p style=\"color: rgba(255, 0, 0, 1)\">a</p>")]
    [InlineData("<section><p>kept</p></section>", "<p>kept</p>")]
    public void Prepare_removes_what_can_do_harm(string html, string expected)
    {
        Assert.Equal(expected, Prepare(html).Body);
    }

    [Fact]
    public void Prepare_keeps_links_to_websites_only()
    {
        Assert.DoesNotContain("javascript", Prepare("<a href=\"javascript:alert(1)\">x</a>").Body);

        var link = Prepare("<a href=\"https://example.org/?a=1&amp;b=2\">x</a>").Body;
        Assert.Contains("href=\"https://example.org/?a=1&amp;b=2\"", link);
        Assert.Contains("rel=\"noopener noreferrer\"", link);
    }

    [Theory]
    [InlineData("<ul class=\"checklist\"><li data-due=\"2031-02-03\">a</li></ul>", true)]
    [InlineData("<ul class=\"checklist\"><li data-due=\"2031-02-30\">a</li></ul>", false)]
    [InlineData("<ul class=\"checklist\"><li data-due=\"soon\">a</li></ul>", false)]
    [InlineData("<p data-due=\"2031-02-03\">a</p>", false)]
    public void Prepare_keeps_real_dates_on_items(string html, bool isKept)
    {
        Assert.Equal(isKept, Prepare(html).Body.Contains("data-due"));
    }

    [Theory]
    [InlineData("<ul class=\"checklist\"><li data-task=\"0123456789abcdef01234567\">a</li></ul>", true)]
    [InlineData("<ul class=\"checklist\"><li data-task=\"x&quot;] { }\">a</li></ul>", false)]
    [InlineData("<p data-task=\"0123456789abcdef01234567\">a</p>", false)]
    public void Prepare_keeps_ids_of_tasks_on_items(string html, bool isKept)
    {
        var note = new Note { Body = html, BodyIsHtml = true };
        NoteBody.Prepare(note);
        Assert.Equal(isKept, note.Body.Contains("data-task"));
    }

    [Fact]
    public void SetLinkedTasksDone_changes_the_items_of_those_tasks_only()
    {
        const string A = "0123456789abcdef0123456a", B = "0123456789abcdef0123456b", C = "0123456789abcdef0123456c";
        var note = new Note
        {
            BodyIsHtml = true,
            Body = $"<ul class=\"checklist\"><li data-task=\"{A}\">a</li><li data-task=\"{B}\" class=\"checked\">b</li><li data-task=\"{C}\" class=\"checked\">c</li><li>d</li></ul>",
        };

        Assert.True(NoteBody.SetLinkedTasksDone(note, new Dictionary<string, bool> { [A] = true, [B] = false }));
        Assert.Equal($"<ul class=\"checklist\"><li data-task=\"{A}\" class=\"checked\">a</li><li data-task=\"{B}\">b</li><li data-task=\"{C}\" class=\"checked\">c</li><li>d</li></ul>", note.Body);
        Assert.False(NoteBody.SetLinkedTasksDone(note, new Dictionary<string, bool> { [A] = true, [B] = false }));
    }

    [Fact]
    public void Prepare_makes_the_text_for_searching()
    {
        Assert.Equal("a & b\nc", Prepare("<p>a &amp; <b>b</b></p><p>c</p>").BodyText);
        Assert.Equal("\u2611 done\n\u2610 open", Prepare("<ul class=\"checklist\"><li class=\"checked\">done</li><li>open</li></ul>").BodyText);
    }

    [Fact]
    public void Prepare_leaves_plain_text_alone()
    {
        var note = new Note { Body = "1 < 2 <b>\0" };
        NoteBody.Prepare(note);
        Assert.Equal("1 < 2 <b>", note.Body);
        Assert.Null(note.BodyText);
        Assert.Equal("<p>1 &lt; 2 &lt;b&gt;</p>", NoteBody.ToHtml(note));
    }

    [Fact]
    public void GetTasks_finds_the_items_of_checklists_only()
    {
        var tasks = NoteBody.GetTasks("<ul><li>bullet</li></ul><ul class=\"checklist\"><li>a<ul><li class=\"checked\">b</li></ul></li><li data-due=\"2031-02-03\" data-repeat=\"1w\">c</li></ul>");

        Assert.Equal(["a", "b", "c"], tasks.Select(x => x.Text));
        Assert.Equal([false, true, false], tasks.Select(x => x.IsDone));
        Assert.Equal(new DateOnly(2031, 2, 3), tasks[2].DueOn);
        Assert.Equal("1w", tasks[2].Repeat);
    }

    [Fact]
    public void SetTaskDone_finds_an_item_that_moved_but_not_one_that_is_gone()
    {
        var note = new Note { BodyIsHtml = true, Body = "<ul class=\"checklist\"><li>new</li><li>milk</li></ul>" };

        // It was the first one when the page was opened
        Assert.True(NoteBody.SetTaskDone(note, 0, "milk", true));
        Assert.Contains("<li class=\"checked\">milk</li>", note.Body);
        Assert.Contains("<li>new</li>", note.Body);
        Assert.False(NoteBody.SetTaskDone(note, 0, "bread", true));
    }

    [Theory]
    [InlineData("1d", true)]
    [InlineData("2w", true)]
    [InlineData("1m-31", true)]
    [InlineData("0d", false)]
    [InlineData("1x", false)]
    [InlineData("", false)]
    public void IsRepeat_knows_the_repeats(string repeat, bool expected)
    {
        Assert.Equal(expected, NoteBody.IsRepeat(repeat));
    }
}
