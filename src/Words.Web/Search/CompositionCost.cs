using Words.Core;

namespace Words.Web.Search;

/// <summary>
/// Judges whether composing from a set of letters is something a browser tab can survive.
/// </summary>
/// <remarks>
/// The engine only hands back control when it finds an answer. A long rack with few answers
/// can therefore hold the page, Stop button included, for as long as it takes to try every
/// subset of the letters, and that roughly doubles with each letter. A terminal can be
/// interrupted at any moment; a page cannot, so here the question is turned down instead.
/// </remarks>
public static class CompositionCost
{
    /// <summary>Two to three seconds of work on a desktop, several times that on a phone.</summary>
    private const double Limit = 2_000_000;

    /// <summary>Measured: splitting each remainder again costs about ten times one split.</summary>
    private const double ThirdComponentFactor = 10;

    /// <summary>A blank is tried as every letter, and each makes the rack one longer.</summary>
    private const double BlankFactor = 26 * 2;

    public static bool IsTooGreat(string letters, int maxComponents)
    {
        ArgumentNullException.ThrowIfNull(letters);

        // Every choice of how many of each letter to take.
        var subsets = SearchKeys.From(letters)
            .CountBy(letter => letter)
            .Aggregate(1d, (product, letter) => product * (letter.Value + 1));

        // About half contain the lowest letter, which is all the composer tries.
        var cost = subsets / 2
            * (letters.AsSpan().ContainsAny('?', '.') ? BlankFactor : 1)
            * (maxComponents > 2 ? ThirdComponentFactor : 1);

        return cost > Limit;
    }
}
