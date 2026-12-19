namespace Words.Web.Search;

/// <summary>
/// One square in the strip beneath the input: a letter you have, or a gap you do not.
/// </summary>
/// <param name="Letter">The letter, or empty for a gap.</param>
public sealed record LetterCell(string Letter)
{
    public static LetterCell Gap { get; } = new(string.Empty);

    /// <summary>A <c>[abc]</c> class: one cell, several possible letters.</summary>
    public static LetterCell Choice { get; } = new("\u00b7");

    public bool IsKnown => Letter.Length > 0;

    /// <summary>
    /// Reads a query as squares: a letter fills one, '.' or '?' leaves one empty, an
    /// ellipsis stands for the three dots it replaced, and '[abc]' is a single cell. Spaces
    /// and punctuation are ignored.
    /// </summary>
    /// <remarks>
    /// Presentational only and deliberately forgiving: it never throws, and a malformed
    /// query is for the engine to report.
    /// </remarks>
    public static IReadOnlyList<LetterCell> Read(string query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var cells = new List<LetterCell>(query.Length);

        for (var i = 0; i < query.Length; i++)
        {
            var c = query[i];

            switch (c)
            {
                case '?' or '.':
                    cells.Add(Gap);
                    break;

                case '\u2026':
                    cells.AddRange([Gap, Gap, Gap]);
                    break;

                case '[':
                    while (i < query.Length && query[i] != ']')
                    {
                        i++;
                    }

                    cells.Add(Choice);
                    break;

                default:
                    if (char.IsLetter(c))
                    {
                        cells.Add(new LetterCell(char.ToUpperInvariant(c).ToString()));
                    }

                    break;
            }
        }

        return cells;
    }
}
