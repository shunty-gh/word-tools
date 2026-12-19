using Words.Core;

namespace Words.Web.Services;

/// <summary>A lexicon ready to answer queries.</summary>
public sealed class LoadedLexicon(Lexicon lexicon)
{
    public WordEngine Engine { get; } = new(lexicon);

    public bool AnagramsReady { get; private set; }

    /// <summary>
    /// Builds the anagram index, which otherwise happens unannounced inside the first
    /// anagram query. Blocks the page for around a second, so paint first.
    /// </summary>
    public void PrepareAnagrams()
    {
        _ = lexicon.DistinctCanonicalForms;
        AnagramsReady = true;
    }
}

/// <summary>
/// Loads the lexicon once and hands it to whoever asks, until the personal words change.
/// </summary>
/// <remarks>
/// Entries are merged at load, so a word added since would otherwise not be found until the
/// page was reloaded. Compared with what is stored rather than told of each addition,
/// because the word may have been added in another tab.
/// </remarks>
public sealed class LexiconService(
    ILexiconSource builtIn,
    StoredPersonalWords personalWords,
    IBrowserPacing pacing)
{
    private Task<LoadedLexicon>? _loading;
    private string? _loadedWords;

    public bool IsLoaded => _loading is { IsCompletedSuccessfully: true } && !WordsHaveChanged();

    /// <summary>
    /// The lexicon, loading it if need be. A caller arriving mid-load waits for that load
    /// rather than starting another; one arriving after a failed load tries again.
    /// </summary>
    public Task<LoadedLexicon> GetAsync()
    {
        if (_loading is null or { IsFaulted: true } || WordsHaveChanged())
        {
            _loadedWords = personalWords.Snapshot();
            _loading = LoadAsync(_loadedWords);
        }

        return _loading;
    }

    /// <summary>Storage that cannot be read now is no reason to drop words already loaded.</summary>
    private bool WordsHaveChanged() =>
        personalWords.Snapshot() is { } stored && stored != _loadedWords;

    private async Task<LoadedLexicon> LoadAsync(string? storedWords)
    {
        await pacing.PaintAsync();

        return new LoadedLexicon(
            await Lexicon.LoadAsync([builtIn, new PersonalLexiconSource(new WordsAsStored(storedWords))]));
    }

    /// <summary>
    /// The words as they were when the load began. Reading storage again part-way through
    /// could give something other than what later changes are judged against.
    /// </summary>
    private sealed class WordsAsStored(string? snapshot) : IPersonalWordStore
    {
        public ValueTask<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default) =>
            new(StoredPersonalWords.Lines(snapshot));

        public ValueTask AddAsync(string displayForm, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
