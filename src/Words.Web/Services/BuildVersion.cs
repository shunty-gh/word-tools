using System.Reflection;

namespace Words.Web.Services;

/// <summary>Which build this is, in a form someone can quote when reporting a problem.</summary>
public static class BuildVersion
{
    private const int ShortCommitLength = 7;

    public static string Current { get; } = Describe(
        typeof(BuildVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>
    /// Shortens the SDK's <c>version+commit</c> to something readable. The commit is kept
    /// because a site can be deployed many times without its version changing.
    /// </summary>
    public static string Describe(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return "unknown";
        }

        var parts = informationalVersion.Split('+', 2);

        return parts.Length == 2 && parts[1].Length > 0
            ? $"{parts[0]} ({parts[1][..Math.Min(ShortCommitLength, parts[1].Length)]})"
            : parts[0];
    }
}
