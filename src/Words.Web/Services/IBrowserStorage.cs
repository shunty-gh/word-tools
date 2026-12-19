namespace Words.Web.Services;

/// <summary>Small pieces of text this browser keeps between visits.</summary>
public interface IBrowserStorage
{
    /// <summary>The stored text, or null when there is none.</summary>
    /// <exception cref="StorageException">The browser refused access.</exception>
    string? Read(string key);

    /// <exception cref="StorageException">The browser refused access, or has no room.</exception>
    void Write(string key, string value);

    /// <summary>
    /// Adds a line to the end of the stored text. Safe against another tab doing the same at
    /// the same moment, which reading and then writing would not be.
    /// </summary>
    /// <exception cref="StorageException">The browser refused access, or has no room.</exception>
    Task AppendLineAsync(string key, string line);
}

/// <summary>The browser would not read or keep something.</summary>
public sealed class StorageException(string message, Exception? inner = null) : Exception(message, inner);
