using Words.Core;

namespace Words.Web.Services;

/// <summary>
/// Which search engine the links on an answer use.
/// </summary>
/// <remarks>
/// The engine's <em>name</em> is stored, never its position in the list, so adding or
/// reordering engines cannot silently change somebody's choice.
/// </remarks>
public sealed class LookupSettings
{
    public const string Key = "words.lookup.engine";

    private readonly IBrowserStorage _storage;

    public LookupSettings(IBrowserStorage storage)
    {
        _storage = storage;
        Engine = WebSearchEngines.ByName(ReadName());
    }

    public WebSearchEngine Engine { get; private set; }

    /// <summary>Uses this engine from now on, and remembers it for next time.</summary>
    /// <exception cref="StorageException">
    /// It could not be remembered. It is still in use until the page is closed.
    /// </exception>
    public void Choose(WebSearchEngine engine)
    {
        ArgumentNullException.ThrowIfNull(engine);

        Engine = engine;
        _storage.Write(Key, engine.Name);
    }

    private string? ReadName()
    {
        try
        {
            return _storage.Read(Key);
        }
        catch (StorageException)
        {
            return null;
        }
    }
}
