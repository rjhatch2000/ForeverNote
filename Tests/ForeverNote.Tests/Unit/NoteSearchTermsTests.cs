using ForeverNote.Services.Notes;

namespace ForeverNote.Tests.Unit;

public class NoteSearchTermsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("\"\"")]
    public void Nothing_gives_no_terms(string? search)
    {
        Assert.Empty(NoteSearchTerms.Parse(search));
    }

    [Fact]
    public void Quotes_keep_words_together()
    {
        Assert.Equal(["green tea", "cup"], NoteSearchTerms.Parse("\"green tea\" cup CUP"));
    }
}
