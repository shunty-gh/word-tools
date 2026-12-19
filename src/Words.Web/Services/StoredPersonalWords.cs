using Words.Core;

namespace Words.Web.Services;

/// <summary>
/// Personal words in this browser's storage, one entry per line.
/// </summary>
/// <remarks>
/// The same plain-text format the CLI and the app write to a file, so a list can be carried
/// between them by copying it.
/// </remarks>
public sealed class StoredPersonalWords(IBrowserStorage storage) : IPersonalWordStore
{
    public const string Key = "words.personal";

    /// <summary>
    /// Every stored line, or none when storage is unavailable: the built-in list is still
    /// worth searching, and <see cref="AddAsync"/> is where the problem gets reported.
    /// </summary>
    public ValueTask<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default) =>
        new(Lines(Snapshot()));

    /// <summary>The whole list as stored, or null when storage is unavailable.</summary>
    public string? Snapshot()
    {
        try
        {
            return storage.Read(Key) ?? string.Empty;
        }
        catch (StorageException)
        {
            return null;
        }
    }

    /// <exception cref="StorageException">The word could not be kept.</exception>
    public async ValueTask AddAsync(string displayForm, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayForm);

        await storage.AppendLineAsync(Key, displayForm.Trim());
    }

    /// <summary>The words in a <see cref="Snapshot"/>.</summary>
    public static IReadOnlyList<string> Lines(string? stored) =>
        (stored ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
