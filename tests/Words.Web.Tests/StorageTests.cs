using Words.Core;
using Words.Web.Services;

namespace Words.Web.Tests;

public class StorageTests
{
    private readonly FakeStorage _storage = new();

    [Fact]
    public async Task KeepsOneWordPerLine()
    {
        var words = new StoredPersonalWords(_storage);

        await words.AddAsync("  bletchley ");
        await words.AddAsync("Red Rum");

        Assert.Equal("bletchley\nRed Rum\n", _storage.Values[StoredPersonalWords.Key]);
        Assert.Equal(["bletchley", "Red Rum"], await words.ReadLinesAsync());
    }

    [Fact]
    public async Task KeepsWordsAddedFromAnotherTab()
    {
        var here = new StoredPersonalWords(_storage);
        var elsewhere = new StoredPersonalWords(_storage);

        await here.ReadLinesAsync();
        await elsewhere.AddAsync("theirs");
        await here.AddAsync("ours");

        Assert.Equal(["theirs", "ours"], await elsewhere.ReadLinesAsync());
    }

    [Theory]
    [InlineData("first")]
    [InlineData("first\r\n")]
    public async Task ReadsAListPastedInFromElsewhere(string stored)
    {
        _storage.Values[StoredPersonalWords.Key] = stored;
        var words = new StoredPersonalWords(_storage);

        await words.AddAsync("second");

        Assert.Equal(["first", "second"], await words.ReadLinesAsync());
    }

    [Fact]
    public async Task NeverWritesOverAListItCouldNotRead()
    {
        _storage.Values[StoredPersonalWords.Key] = "precious\n";
        _storage.RefusesReads = true;
        var words = new StoredPersonalWords(_storage);

        Assert.Empty(await words.ReadLinesAsync());
        await Assert.ThrowsAsync<StorageException>(async () => await words.AddAsync("new"));
        Assert.Equal("precious\n", _storage.Values[StoredPersonalWords.Key]);
    }

    [Fact]
    public void RemembersTheSearchEngineByName()
    {
        new LookupSettings(_storage).Choose(WebSearchEngines.ByName("Ecosia"));

        Assert.Equal("Ecosia", _storage.Values[LookupSettings.Key]);
        Assert.Equal("Ecosia", new LookupSettings(_storage).Engine.Name);
    }

    [Fact]
    public void FallsBackToTheDefaultEngine()
    {
        Assert.Equal(WebSearchEngines.Default, new LookupSettings(_storage).Engine);

        _storage.Values[LookupSettings.Key] = "Gone";
        Assert.Equal(WebSearchEngines.Default, new LookupSettings(_storage).Engine);

        _storage.RefusesReads = true;
        Assert.Equal(WebSearchEngines.Default, new LookupSettings(_storage).Engine);
    }

    [Theory]
    [InlineData("1.2.0+95a32c4deadbeef", "1.2.0 (95a32c4)")]
    [InlineData("1.2.0+abc", "1.2.0 (abc)")]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData(null, "unknown")]
    public void DescribesTheBuild(string? informational, string expected) =>
        Assert.Equal(expected, BuildVersion.Describe(informational));
}
