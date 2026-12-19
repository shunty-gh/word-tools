using Words.Web.Search;

namespace Words.Web.Tests;

public class LetterCellTests
{
    /// <summary>Cells as text: letters as themselves, '_' for a gap, '*' for a choice.</summary>
    private static string Draw(string query) => string.Concat(
        LetterCell.Read(query).Select(c => !c.IsKnown ? "_" : c == LetterCell.Choice ? "*" : c.Letter));

    [Theory]
    [InlineData("", "")]
    [InlineData("a?.d", "A__D")]
    [InlineData("a\u2026d", "A___D")]
    [InlineData("a[bc]d", "A*D")]
    [InlineData("a[^bc]d", "A*D")]
    [InlineData("red herring", "REDHERRING")]
    [InlineData("it's-1", "ITS")]
    public void DrawsOneSquarePerLetterOfTheAnswer(string query, string expected) =>
        Assert.Equal(expected, Draw(query));

    [Theory]
    [InlineData("a[bc", "A*")]
    [InlineData("a]b", "AB")]
    public void ToleratesAnUnfinishedPattern(string query, string expected) =>
        Assert.Equal(expected, Draw(query));
}
