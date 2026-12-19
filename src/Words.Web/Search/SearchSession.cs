using System.Diagnostics;
using Words.Core;
using Words.Web.Services;

namespace Words.Web.Search;

/// <summary>
/// What the search page is asking, what came back, and everything in between.
/// </summary>
public sealed class SearchSession(
    LexiconService lexicon,
    IPersonalWordStore personalWords,
    LookupSettings lookup,
    IBrowserPacing pacing)
{
    /// <summary>
    /// Nobody reads thousands of rows, and a broad composition can produce tens of
    /// thousands. The count reported is always the true one.
    /// </summary>
    public const int DisplayLimit = 500;

    /// <summary>
    /// How many answers to hold before discarding all but the most likely. A broad
    /// composition finds millions: keeping them would exhaust a phone, and sorting them all
    /// at the end would freeze the page for seconds.
    /// </summary>
    private const int HoldLimit = 10_000;

    /// <summary>How long a search may hold the page before letting a click or key through.</summary>
    public TimeSpan LongestHold { get; init; } = TimeSpan.FromMilliseconds(50);

    /// <summary>How often a running search redraws its count.</summary>
    public TimeSpan ProgressInterval { get; init; } = TimeSpan.FromMilliseconds(250);

    private const string LoadingStatus = "Loading the word list…";
    private const string LoadFailedStatus = "The word list could not be loaded. Reload the page to try again.";

    private const string TooGreatStatus =
        "Building answers from that many letters could freeze this page, so it was not tried.";

    private CancellationTokenSource? _running;

    /// <summary>Raised whenever something shown has changed outside an ordinary UI event.</summary>
    public event Action? Changed;

    public string Query { get; set; } = string.Empty;

    /// <summary>False solves a crossword pattern, true solves an anagram.</summary>
    public bool IsAnagram { get; set; }

    public bool Compose { get; set; }

    public bool ShowOptions { get; set; }

    public SortOrder Sort { get; set; } = SortOrder.Alpha;

    public bool IncludeRacy { get; set; }

    public bool SingleWordsOnly { get; set; }

    public bool OnlyMyWords { get; set; }

    public int MaxComponents { get; set; } = CompositionOptions.Default.MaxComponents;

    public int MinComponentLength { get; set; } = CompositionOptions.Default.MinComponentLength;

    public string Status { get; private set; } = LoadingStatus;

    /// <summary>Whether the status is about something wrong with the query as typed.</summary>
    public bool IsQueryInvalid { get; private set; }

    /// <summary>Whether there is work under way worth showing as such.</summary>
    public bool IsBusy { get; private set; } = true;

    /// <summary>Whether that work is a search, which can be stopped. Loading cannot.</summary>
    public bool CanStop => _running is not null;

    /// <summary>How many answers the running search has found so far.</summary>
    public int FoundSoFar { get; private set; }

    public IReadOnlyList<AnswerRow> Answers { get; private set; } = [];

    public WebSearchEngine LookupEngine => lookup.Engine;

    /// <summary>Loads the lexicon ahead of the first search.</summary>
    public async Task StartAsync()
    {
        var status = "Ready.";

        try
        {
            await lexicon.GetAsync();
        }
        catch (Exception)
        {
            status = LoadFailedStatus;
        }

        // A search or an added word may have claimed the status line meanwhile.
        if (_running is null && Status == LoadingStatus)
        {
            Status = status;
            IsBusy = false;
            Changed?.Invoke();
        }
    }

    public void ChooseLookupEngine(string? name)
    {
        try
        {
            lookup.Choose(WebSearchEngines.ByName(name));
        }
        catch (StorageException)
        {
            Status = $"Using {lookup.Engine.Name} until you close this page. "
                + "This browser's storage is full or turned off, so the choice was not saved.";
        }
    }

    /// <summary>
    /// Adds a word to the personal list and discards the loaded lexicon, so the next search
    /// finds it.
    /// </summary>
    /// <returns>What was wrong with the word, or null when it was added.</returns>
    public async Task<string?> AddWordAsync(string? displayForm)
    {
        var word = displayForm?.Trim() ?? string.Empty;

        if (word.Length == 0)
        {
            return "Type a word or phrase to add.";
        }

        if (SearchKeys.From(word).Length == 0)
        {
            return $"'{word}' has no letters, so it could never be an answer.";
        }

        // The stored list keeps the hand-editable file format, where this marks a comment.
        if (word.StartsWith('#'))
        {
            return "A word cannot start with '#'.";
        }

        try
        {
            await personalWords.AddAsync(word);
        }
        catch (StorageException)
        {
            return $"'{word}' was not saved. This browser's storage is full or turned off.";
        }

        lexicon.Invalidate();

        // A running search still owns the status line and will report its own outcome.
        if (_running is null)
        {
            IsBusy = false;
            IsQueryInvalid = false;
            Status = $"Added '{word}'. It will be included from your next search.";
        }

        return null;
    }

    /// <summary>Abandons the running search, if there is one.</summary>
    public void Stop() => _running?.Cancel();

    public async Task SearchAsync()
    {
        // Abandoned rather than awaited: the user has moved on. Everything the old search
        // does from here is ignored, because it is no longer the one in _running.
        _running?.Cancel();
        _running = null;

        Answers = [];
        FoundSoFar = 0;
        IsQueryInvalid = false;

        if (string.IsNullOrWhiteSpace(Query))
        {
            IsBusy = false;
            Status = "Type something to search for.";
            return;
        }

        using var running = new CancellationTokenSource();
        _running = running;
        IsBusy = true;

        // Read before the first await, because the form stays live while this runs.
        var ask = ReadForm();
        var sort = Sort;
        var isAnagram = IsAnagram;
        var isTooGreat = IsAnagram && Compose && CompositionCost.IsTooGreat(Query, MaxComponents);
        var canUseFewerWords = MaxComponents > 2;
        var hasBlank = Query.AsSpan().ContainsAny('?', '.');

        try
        {
            var stopwatch = Stopwatch.StartNew();

            Report(running, lexicon.IsLoaded ? "Searching…" : LoadingStatus);
            var loaded = await lexicon.GetAsync().WaitAsync(running.Token);

            // Asked before any slow step, so a typing mistake is reported at once.
            var matches = ask(loaded.Engine, running.Token);

            if (isTooGreat)
            {
                // Not marked invalid: there is nothing wrong with the letters as typed.
                Report(running, TooGreatStatus + (canUseFewerWords
                    ? " Try building from 2 words."
                    : hasBlank ? " Try it without the blank." : string.Empty));
                return;
            }

            if (isAnagram && !loaded.AnagramsReady)
            {
                Report(running, "Getting anagrams ready…");
                await pacing.PaintAsync();
                running.Token.ThrowIfCancellationRequested();
                loaded.PrepareAnagrams();
            }

            Report(running, "Searching…");
            await pacing.PaintAsync();

            var (found, total) = await CollectAsync(matches, running);

            running.Token.ThrowIfCancellationRequested();

            Answers = [.. MatchOrdering.Arrange(found, sort, DisplayLimit).Select(AnswerRow.From)];
            Status = Describe(Answers.Count, total, stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            Report(running, "Cancelled.");
        }
        catch (QuerySyntaxException error)
        {
            IsQueryInvalid = ReferenceEquals(_running, running);
            Report(running, error.Message);
        }
        catch (Exception) when (!lexicon.IsLoaded)
        {
            Report(running, LoadFailedStatus);
        }
        finally
        {
            if (ReferenceEquals(_running, running))
            {
                _running = null;
                IsBusy = false;
                Changed?.Invoke();
            }
        }
    }

    /// <summary>Shows progress, unless a newer search has taken over.</summary>
    private void Report(CancellationTokenSource running, string status)
    {
        if (ReferenceEquals(_running, running))
        {
            Status = status;
            Changed?.Invoke();
        }
    }

    private Func<WordEngine, CancellationToken, IAsyncEnumerable<Match>> ReadForm()
    {
        var filter = new EntryFilter
        {
            Sources = OnlyMyWords ? Sources.Personal : Sources.All,
            IncludeRacy = IncludeRacy,
            Kinds = SingleWordsOnly ? EntryKinds.SingleWord : EntryKinds.All,
        };

        if (!IsAnagram)
        {
            var pattern = new PatternQuery { Pattern = Query, Filter = filter };
            return (engine, token) => engine.QueryAsync(pattern, token);
        }

        var anagram = new AnagramQuery
        {
            Letters = Query,
            Filter = filter,
            Compose = Compose
                ? new CompositionOptions
                {
                    MaxComponents = MaxComponents,
                    MinComponentLength = MinComponentLength,
                }
                : null,
        };

        return (engine, token) => engine.QueryAsync(anagram, token);
    }

    /// <summary>The answers worth choosing from, and how many there were altogether.</summary>
    private async Task<(List<Match> Found, int Total)> CollectAsync(
        IAsyncEnumerable<Match> matches,
        CancellationTokenSource running)
    {
        var found = new List<Match>();
        var total = 0;
        var held = Stopwatch.StartNew();
        var sinceProgress = Stopwatch.StartNew();

        await foreach (var match in matches)
        {
            found.Add(match);
            total++;

            if (found.Count >= HoldLimit)
            {
                found = [.. MatchOrdering.Arrange(found, SortOrder.Score, DisplayLimit)];
            }

            if (held.Elapsed < LongestHold)
            {
                continue;
            }

            if (sinceProgress.Elapsed >= ProgressInterval && ReferenceEquals(_running, running))
            {
                FoundSoFar = total;
                Changed?.Invoke();
                sinceProgress.Restart();
            }

            await pacing.YieldAsync();
            running.Token.ThrowIfCancellationRequested();
            held.Restart();
        }

        return (found, total);
    }

    private static string Describe(int shown, int total, long elapsedMs)
    {
        if (total == 0)
        {
            return "No answers.";
        }

        var answers = total == 1 ? "1 answer" : $"{total:N0} answers";
        var limited = shown < total ? $", showing the {shown:N0} most likely" : string.Empty;

        return $"{answers}{limited} in {elapsedMs:N0} ms.";
    }
}
