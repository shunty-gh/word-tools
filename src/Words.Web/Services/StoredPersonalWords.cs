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
    public ValueTask<IReadOnlyList<string>> ReadLinesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return new(Lines(storage.Read(Key)));
        }
        catch (StorageException)
        {
            return new(Array.Empty<string>());
        }
    }

    /// <exception cref="StorageException">The word could not be kept.</exception>
    public ValueTask AddAsync(string displayForm, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayForm);

        // Always from what is stored now, never from a copy held here: another tab may have
        // added words since this one loaded. A failed read must stop the write, or the new
        // word would replace the list it could not see.
        var stored = storage.Read(Key) ?? string.Empty;

        if (stored.Length > 0 && !stored.EndsWith('\n'))
        {
            stored += "\n";
        }

        storage.Write(Key, stored + displayForm.Trim() + "\n");
        return ValueTask.CompletedTask;
    }

    private static string[] Lines(string? stored) =>
        (stored ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
