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
/// Loads the lexicon once and hands it to whoever asks.
/// </summary>
public sealed class LexiconService(
    ILexiconSource builtIn,
    IPersonalWordStore personalWords,
    IBrowserPacing pacing)
{
    private Task<LoadedLexicon>? _loading;

    public bool IsLoaded => _loading is { IsCompletedSuccessfully: true };

    /// <summary>
    /// The lexicon, loading it if need be. A caller arriving mid-load waits for that load
    /// rather than starting another; one arriving after a failed load tries again.
    /// </summary>
    public Task<LoadedLexicon> GetAsync()
    {
        if (_loading is null or { IsFaulted: true })
        {
            _loading = LoadAsync();
        }

        return _loading;
    }

    /// <summary>
    /// Discards the loaded lexicon so the next query rebuilds it. Entries are merged at
    /// load, so a word just added would otherwise not be found until the page was reloaded.
    /// </summary>
    public void Invalidate() => _loading = null;

    private async Task<LoadedLexicon> LoadAsync()
    {
        await pacing.PaintAsync();

        return new LoadedLexicon(
            await Lexicon.LoadAsync([builtIn, new PersonalLexiconSource(personalWords)]));
    }
}
