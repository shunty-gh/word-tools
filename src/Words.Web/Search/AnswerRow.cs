using Words.Core;

namespace Words.Web.Search;

/// <summary>
/// One answer, with a short tag when there is something about it worth knowing at a glance
/// while filling a grid.
/// </summary>
/// <param name="CanLookUp">
/// Whether looking this answer up would mean anything. A composition is several words that
/// happen to use the right letters, so it has no definition and no synonyms.
/// </param>
public sealed record AnswerRow(string Answer, string Tag, bool CanLookUp)
{
    public static AnswerRow From(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);

        return new AnswerRow(match.DisplayForm, TagFor(match), !match.IsComposition);
    }

    /// <summary>
    /// Your own words come first: that an answer is one you added matters more than what
    /// kind of word it is.
    /// </summary>
    private static string TagFor(Match match)
    {
        if (match.Components.Any(c => c.Sources.HasFlag(Sources.Personal)))
        {
            return "yours";
        }

        if (match.Components.Any(c => c.Kinds.HasFlag(EntryKinds.ProperNoun)))
        {
            return "name";
        }

        return match.Components.Any(c => c.Kinds.HasFlag(EntryKinds.Phrase)) ? "phrase" : string.Empty;
    }
}
