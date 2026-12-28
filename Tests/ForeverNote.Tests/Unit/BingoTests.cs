using ForeverNote.Services.Projects;

namespace ForeverNote.Tests.Unit;

public class BingoTests
{
    [Theory]
    [InlineData("x.. .x. ...", "")]
    [InlineData("xxx ... ...", "0,1,2")]
    [InlineData("x.. x.x x..", "0,3,6")]
    [InlineData("x.. .x. ..x", "0,4,8")]
    [InlineData("..x .x. x..", "2,4,6")]
    [InlineData("xxx x.. x..", "0,1,2,3,6")]
    [InlineData("...x ..x. .x.. x...", "3,6,9,12")]
    [InlineData(".... .... xxxx ....", "8,9,10,11")]
    // Three in a row isn't enough on a larger card
    [InlineData("xxx. .... .... ....", "")]
    public void Lines(string card, string expected)
    {
        var rows = card.Split(' ');
        Assert.Equal(expected, string.Join(",", BingoService.FindBingo(rows.Length, string.Concat(rows).Select(x => x == 'x').ToList()).Order()));
    }
}
