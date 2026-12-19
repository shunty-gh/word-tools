using Words.Core;
using Words.Web.Search;
using Words.Web.Services;

namespace Words.Web.Tests;

public class SearchSessionTests
{
    private static Task SearchAsync(SearchSession session, string query)
    {
        session.Query = query;
        return session.SearchAsync();
    }

    [Fact]
    public async Task SaysItIsLoadingAndThenReady()
    {
        var harness = new Harness("cat");
        Assert.Equal("Loading the word list…", harness.Session.Status);
        Assert.True(harness.Session.IsBusy);

        await harness.Session.StartAsync();

        Assert.Equal("Ready.", harness.Session.Status);
        Assert.False(harness.Session.IsBusy);
    }

    [Fact]
    public async Task SolvesAPattern()
    {
        var harness = new Harness("cot", "cat", "dog");

        await SearchAsync(harness.Session, "c.t");

        Assert.Equal(["cat", "cot"], harness.Answers);
        Assert.StartsWith("2 answers in ", harness.Session.Status, StringComparison.Ordinal);
        Assert.False(harness.Session.IsBusy);
    }

    [Fact]
    public async Task CountsASingleAnswerInTheSingular()
    {
        var harness = new Harness("cat");

        await SearchAsync(harness.Session, "c.t");

        Assert.StartsWith("1 answer in ", harness.Session.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaysSoWhenNothingMatches()
    {
        var harness = new Harness("cat");

        await SearchAsync(harness.Session, "zzz");

        Assert.Equal("No answers.", harness.Session.Status);
    }

    [Fact]
    public async Task WarnsOfTheWaitBeforeTheFirstAnagramOnly()
    {
        const string Warning = "Getting anagrams ready…";
        var harness = new Harness("listen", "silent");
        harness.Session.IsAnagram = true;

        await SearchAsync(harness.Session, "enlist");
        Assert.Contains(Warning, harness.Statuses);
        Assert.Equal(["listen", "silent"], harness.Answers);

        harness.Statuses.Clear();
        await SearchAsync(harness.Session, "enlist");
        Assert.DoesNotContain(Warning, harness.Statuses);
    }

    [Fact]
    public async Task ComposesOnlyWhenAsked()
    {
        var harness = new Harness("cat", "dog");
        harness.Session.IsAnagram = true;

        await SearchAsync(harness.Session, "catdog");
        Assert.Empty(harness.Answers);

        harness.Session.Compose = true;
        await SearchAsync(harness.Session, "catdog");

        var row = Assert.Single(harness.Session.Answers);
        Assert.Equal("cat dog", row.Answer);
        Assert.False(row.CanLookUp);
    }

    [Fact]
    public async Task HonoursTheCompositionBounds()
    {
        var harness = new Harness("cat", "dog", "pig");
        harness.Session.IsAnagram = harness.Session.Compose = true;

        await SearchAsync(harness.Session, "catdogpig");
        Assert.Empty(harness.Answers);

        harness.Session.MaxComponents = 3;
        await SearchAsync(harness.Session, "catdogpig");
        Assert.Single(harness.Answers);

        harness.Session.MinComponentLength = 4;
        await SearchAsync(harness.Session, "catdogpig");
        Assert.Empty(harness.Answers);
    }

    [Fact]
    public async Task ReportsASyntaxErrorAgainstTheQuery()
    {
        var harness = new Harness("cat");

        await SearchAsync(harness.Session, "c[t");

        Assert.True(harness.Session.IsQueryInvalid);
        Assert.Contains("no matching ']'", harness.Session.Status, StringComparison.Ordinal);
        Assert.False(harness.Session.IsBusy);

        await SearchAsync(harness.Session, "c.t");
        Assert.False(harness.Session.IsQueryInvalid);
    }

    [Fact]
    public async Task AsksForAQueryWhenThereIsNone()
    {
        var harness = new Harness("cat");
        await SearchAsync(harness.Session, "c.t");

        await SearchAsync(harness.Session, "  ");

        Assert.Empty(harness.Answers);
        Assert.Equal("Type something to search for.", harness.Session.Status);
    }

    [Fact]
    public async Task ShowsTheMostLikelyFiveHundredAndCountsThemAll()
    {
        var all = from a in "abcdefghij" from b in "abcdefghij" from c in "abcdef" select $"{a}{b}{c}";
        var harness = new Harness([.. all]);

        await SearchAsync(harness.Session, "...");

        Assert.Equal(SearchSession.DisplayLimit, harness.Session.Answers.Count);
        Assert.StartsWith("600 answers, showing the 500 most likely in ", harness.Session.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANewSearchReplacesTheRunningOne()
    {
        var harness = new Harness("cat", "dog");
        await harness.Session.StartAsync();

        // Holds the first search at its first paint until the second has finished.
        var gate = new TaskCompletionSource();
        harness.Pacing.Paint = () => gate.Task;
        var first = SearchAsync(harness.Session, "c.t");
        Assert.True(harness.Session.CanStop);

        harness.Pacing.Paint = () => Task.CompletedTask;
        await SearchAsync(harness.Session, "d.g");
        var status = harness.Session.Status;

        gate.SetResult();
        await first;

        Assert.Equal(["dog"], harness.Answers);
        Assert.Equal(status, harness.Session.Status);
        Assert.False(harness.Session.IsBusy);
    }

    [Fact]
    public async Task AnOldSearchFinishingDoesNotEndTheNewOne()
    {
        var harness = new Harness("cat", "dog");
        await harness.Session.StartAsync();
        var gates = new Queue<TaskCompletionSource>([new(), new()]);
        var (firstGate, secondGate) = (gates.First(), gates.Last());
        harness.Pacing.Paint = () => gates.Dequeue().Task;

        var first = SearchAsync(harness.Session, "c.t");
        var second = SearchAsync(harness.Session, "d.g");
        firstGate.SetResult();
        await first;

        Assert.True(harness.Session.IsBusy);
        Assert.Equal("Searching…", harness.Session.Status);

        secondGate.SetResult();
        await second;
        Assert.Equal(["dog"], harness.Answers);
    }

    [Fact]
    public async Task StopAbandonsTheSearch()
    {
        var harness = new Harness("cat");
        await harness.Session.StartAsync();
        var gate = new TaskCompletionSource();
        harness.Pacing.Paint = () => gate.Task;

        var search = SearchAsync(harness.Session, "c.t");
        harness.Session.Stop();
        gate.SetResult();
        await search;

        Assert.Empty(harness.Answers);
        Assert.Equal("Cancelled.", harness.Session.Status);
        Assert.False(harness.Session.CanStop);
    }

    [Fact]
    public async Task StopsPartWayThroughTheAnswers()
    {
        var harness = new Harness("cat", "cot", "cut");
        await harness.Session.StartAsync();
        var gate = new TaskCompletionSource();
        harness.Pacing.Yield = () => gate.Task;

        var search = SearchAsync(harness.Session, "c.t");
        Assert.Equal(1, harness.Session.FoundSoFar);
        Assert.True(harness.Session.CanStop);

        harness.Session.Stop();
        gate.SetResult();
        await search;

        Assert.Empty(harness.Answers);
        Assert.Equal("Cancelled.", harness.Session.Status);
    }

    [Fact]
    public async Task ReplacesASearchPartWayThroughItsAnswers()
    {
        var harness = new Harness("cat", "cot", "dog");
        await harness.Session.StartAsync();
        var gate = new TaskCompletionSource();
        harness.Pacing.Yield = () => gate.Task;
        var first = SearchAsync(harness.Session, "c.t");

        harness.Pacing.Yield = () => Task.CompletedTask;
        await SearchAsync(harness.Session, "d.g");
        gate.SetResult();
        await first;

        Assert.Equal(["dog"], harness.Answers);
        Assert.Equal(1, harness.Session.FoundSoFar);
    }

    [Fact]
    public async Task KeepsTheMostLikelyHoweverManyThereAre()
    {
        const string Letters = "zyxwvutsrqponmlkjihgfedcba";
        var all = (from a in Letters from b in Letters from c in Letters select $"{a}{b}{c}").ToArray();
        var harness = new Harness(all);

        await SearchAsync(harness.Session, "...");

        // Equally likely, so the alphabet decides, and the winners arrive last.
        Assert.Equal(all.Order(StringComparer.Ordinal).Take(SearchSession.DisplayLimit), harness.Answers);
        Assert.StartsWith($"{all.Length:N0} answers, showing the 500", harness.Session.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FiltersAndOrdersAsAsked()
    {
        var harness = new Harness("red herring", "red-herring", "redherring");
        await SearchAsync(harness.Session, "red.......");
        Assert.Contains(harness.Session.Answers, a => a.Tag == "phrase");

        harness.Session.SingleWordsOnly = true;
        await SearchAsync(harness.Session, "red.......");
        Assert.DoesNotContain("red herring", harness.Answers);

        harness.Session.OnlyMyWords = true;
        await SearchAsync(harness.Session, "red.......");
        Assert.Empty(harness.Answers);
    }

    [Fact]
    public async Task FindsAWordOnceItIsAdded()
    {
        var harness = new Harness("cat");
        await harness.Session.StartAsync();

        Assert.Null(await harness.Session.AddWordAsync(" zyx "));
        Assert.Equal("Added 'zyx'. It will be included from your next search.", harness.Session.Status);

        await SearchAsync(harness.Session, "z.x");
        Assert.Equal("yours", Assert.Single(harness.Session.Answers).Tag);
        Assert.Equal(2, harness.Source.Loads);
    }

    [Fact]
    public async Task FindsAWordAddedInAnotherTab()
    {
        var harness = new Harness("cat");
        await SearchAsync(harness.Session, "z.x");
        Assert.Empty(harness.Answers);

        await new StoredPersonalWords(harness.Storage).AddAsync("zyx");
        await SearchAsync(harness.Session, "z.x");
        Assert.Equal(["zyx"], harness.Answers);

        await SearchAsync(harness.Session, "z.x");
        Assert.Equal(2, harness.Source.Loads);
    }

    [Fact]
    public async Task KeepsLoadedWordsWhenStorageIsLaterRefused()
    {
        var harness = new Harness("cat");
        await harness.Words.AddAsync("zyx");
        await harness.Session.StartAsync();

        harness.Storage.RefusesReads = true;
        await SearchAsync(harness.Session, "z.x");

        Assert.Equal(["zyx"], harness.Answers);
        Assert.Equal(1, harness.Source.Loads);
    }

    [Fact]
    public async Task KeepsItsWordsWhenStorageIsRefusedPartWayThroughTheLoad()
    {
        var harness = new Harness("cat");
        await harness.Words.AddAsync("zyx");
        harness.Pacing.Paint = () =>
        {
            harness.Storage.RefusesReads = true;
            return Task.CompletedTask;
        };

        await SearchAsync(harness.Session, "z.x");

        Assert.Equal(["zyx"], harness.Answers);
    }

    [Fact]
    public async Task PicksUpWordsOnceStorageIsBack()
    {
        var harness = new Harness("cat");
        await harness.Words.AddAsync("zyx");
        harness.Storage.RefusesReads = true;
        await SearchAsync(harness.Session, "z.x");
        Assert.Empty(harness.Answers);

        harness.Storage.RefusesReads = false;
        await SearchAsync(harness.Session, "z.x");
        Assert.Equal(["zyx"], harness.Answers);
    }

    [Fact]
    public async Task AllowsASemicolonThatIsNotAScore()
    {
        var harness = new Harness("cat");

        Assert.Null(await harness.Session.AddWordAsync("stop;go"));
    }

    [Fact]
    public async Task StopsLookingBusyWhenAnEngineCouldNotBeSavedDuringTheLoad()
    {
        var harness = new Harness("cat");
        harness.Storage.RefusesWrites = true;
        var gate = new TaskCompletionSource();
        harness.Pacing.Paint = () => gate.Task;

        var loading = harness.Session.StartAsync();
        harness.Session.ChooseLookupEngine("Bing");
        gate.SetResult();
        await loading;

        Assert.False(harness.Session.IsBusy);
        Assert.Contains("was not saved", harness.Session.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DoesNotStartASearchStoppedBeforeItBegan()
    {
        var harness = new Harness("cat");
        await harness.Session.StartAsync();
        var gate = new TaskCompletionSource();
        harness.Pacing.Paint = () => gate.Task;

        var search = SearchAsync(harness.Session, "c.t");
        harness.Session.Stop();
        gate.SetResult();
        await search;

        Assert.Equal(0, harness.Session.FoundSoFar);
        Assert.Equal("Cancelled.", harness.Session.Status);
    }

    [Theory]
    [InlineData("", "Type a word or phrase to add.")]
    [InlineData("123", "'123' has no letters, so it could never be an answer.")]
    [InlineData("#tag", "A word cannot start with '#'.")]
    [InlineData("Area;51", "A word cannot end with ';' and a number.")]
    [InlineData("Area; 51", "A word cannot end with ';' and a number.")]
    public async Task RefusesWhatCouldNeverBeAnAnswer(string word, string expected)
    {
        var harness = new Harness("cat");

        Assert.Equal(expected, await harness.Session.AddWordAsync(word));
        Assert.Empty(harness.Storage.Values);
    }

    [Fact]
    public async Task SaysSoWhenAWordCannotBeKept()
    {
        var harness = new Harness("cat");
        harness.Storage.RefusesWrites = true;

        Assert.Equal(
            "'zyx' was not saved. This browser's storage is full or turned off.",
            await harness.Session.AddWordAsync("zyx"));
    }

    [Fact]
    public void UsesAnEngineItCouldNotSave()
    {
        var harness = new Harness("cat");
        harness.Storage.RefusesWrites = true;

        harness.Session.ChooseLookupEngine("Bing");

        Assert.Equal("Bing", harness.Session.LookupEngine.Name);
        Assert.Contains("was not saved", harness.Session.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecoversFromAFailedLoad()
    {
        var harness = new Harness("cat");
        harness.Source.Fails = true;

        await harness.Session.StartAsync();
        Assert.Contains("could not be loaded", harness.Session.Status, StringComparison.Ordinal);

        await SearchAsync(harness.Session, "c.t");
        Assert.Contains("could not be loaded", harness.Session.Status, StringComparison.Ordinal);

        harness.Source.Fails = false;
        await SearchAsync(harness.Session, "c.t");
        Assert.Equal(["cat"], harness.Answers);
    }
}
