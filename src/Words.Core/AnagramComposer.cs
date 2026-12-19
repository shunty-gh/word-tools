namespace Words.Core;

/// <summary>
/// Assembles answers out of several entries whose letters together account for exactly the
/// letters supplied.
/// </summary>
/// <remarks>
/// Each partition is produced once, not once per ordering, by requiring that every
/// component taken contains the lowest letter still unused. Without that rule <c>CAT DOG</c>
/// and <c>DOG CAT</c> are both found, and the duplication compounds with each component.
/// <para>
/// Several entries can share one canonical form, so a single partition may yield several
/// answers — <c>ACT</c> is both <c>act</c> and <c>cat</c>. All of them are returned; they
/// are genuinely different answers.
/// </para>
/// </remarks>
internal sealed class AnagramComposer(Lexicon lexicon, EntryFilter filter, CompositionOptions options)
{
    /// <summary>
    /// How many candidates to try between pauses. Enough to cost little, few enough that a
    /// browser stays responsive through a long stretch with no answers.
    /// </summary>
    private const int PauseInterval = 256;

    /// <summary>
    /// How many lookups to remember. A long rack has millions of candidates, nearly all of
    /// them matching nothing, and remembering every one would exhaust a phone or a browser.
    /// </summary>
    private const int RememberedLimit = 100_000;

    private int _tried;

    private readonly Dictionary<string, Entry[]> _eligibleByCanonicalForm = new(StringComparer.Ordinal);

    /// <summary>
    /// Every way of assembling the rack from two or more eligible entries, interspersed with
    /// nulls. A null is not an answer but a chance to pause: answers can be arbitrarily far
    /// apart, so a caller that only got control back with each one could be held up for
    /// seconds.
    /// </summary>
    /// <param name="rack">The full set of letters, sorted.</param>
    public IEnumerable<Match?> Compose(string rack, CancellationToken cancellationToken)
    {
        var counts = new int[26];

        foreach (var letter in rack)
        {
            counts[letter - 'A']++;
        }

        foreach (var components in Partition(counts, rack.Length, options.MaxComponents, cancellationToken))
        {
            if (components is null)
            {
                yield return null;
                continue;
            }

            // A single component is just an ordinary anagram, which the caller has already
            // reported. Generating and discarding it costs one lookup of the whole rack.
            if (components.Length > 1)
            {
                yield return new Match(components);
            }
        }
    }

    private IEnumerable<Entry[]?> Partition(
        int[] counts,
        int remaining,
        int componentsLeft,
        CancellationToken cancellationToken)
    {
        if (remaining == 0)
        {
            yield return [];
            yield break;
        }

        if (componentsLeft == 0)
        {
            yield break;
        }

        if (componentsLeft == 1)
        {
            // Nothing may be left over, so the only candidate is everything that remains.
            foreach (var entry in EligibleFor(CanonicalForm(counts, remaining)))
            {
                yield return [entry];
            }

            yield break;
        }

        if (remaining < options.MinComponentLength)
        {
            yield break;
        }

        var lowest = LowestLetter(counts);

        foreach (var candidate in SubMultisetsContaining(counts, lowest, options.MinComponentLength))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (++_tried % PauseInterval == 0)
            {
                yield return null;
            }

            if (candidate is null)
            {
                continue;
            }

            var rest = remaining - candidate.Length;
            if (rest != 0 && rest < options.MinComponentLength)
            {
                continue;
            }

            var entries = EligibleFor(candidate);
            if (entries.Length == 0)
            {
                continue;
            }

            Take(counts, candidate, -1);

            foreach (var tail in Partition(counts, rest, componentsLeft - 1, cancellationToken))
            {
                if (tail is null)
                {
                    yield return null;
                    continue;
                }

                foreach (var entry in entries)
                {
                    yield return [entry, .. tail];
                }
            }

            Take(counts, candidate, +1);
        }
    }

    /// <summary>
    /// Every sub-multiset of <paramref name="counts"/> that includes at least one
    /// <paramref name="mustInclude"/>, as canonical forms, with a null for each one shorter
    /// than <paramref name="minSize"/> so that a long run of those can be paused too.
    /// </summary>
    /// <remarks>
    /// Lazy, because a long rack has millions and building them all first would hold the
    /// caller up for as long as it takes. Counts up like an odometer, last letter fastest.
    /// </remarks>
    /// <param name="mustInclude">The lowest letter present in <paramref name="counts"/>.</param>
    private static IEnumerable<string?> SubMultisetsContaining(int[] counts, int mustInclude, int minSize)
    {
        // Copied because the caller changes the counts between one candidate and the next.
        var available = (int[])counts.Clone();
        var taken = new int[available.Length];
        taken[mustInclude] = 1;
        var length = 1;

        while (true)
        {
            yield return length >= minSize ? CanonicalForm(taken, length) : null;

            var letter = available.Length - 1;

            while (letter >= mustInclude && taken[letter] == available[letter])
            {
                var fewest = letter == mustInclude ? 1 : 0;
                length -= taken[letter] - fewest;
                taken[letter] = fewest;
                letter--;
            }

            if (letter < mustInclude)
            {
                yield break;
            }

            taken[letter]++;
            length++;
        }
    }

    /// <summary>Entries with this canonical form that may be used as a component.</summary>
    private Entry[] EligibleFor(string canonicalForm)
    {
        if (_eligibleByCanonicalForm.TryGetValue(canonicalForm, out var cached))
        {
            return cached;
        }

        var eligible = lexicon.WithCanonicalForm(canonicalForm)
            .Where(e => filter.Allows(e) && CompositionOptions.IsEligibleComponent(e))
            .ToArray();

        if (_eligibleByCanonicalForm.Count < RememberedLimit)
        {
            _eligibleByCanonicalForm[canonicalForm] = eligible;
        }

        return eligible;
    }

    private static int LowestLetter(int[] counts)
    {
        for (var letter = 0; letter < counts.Length; letter++)
        {
            if (counts[letter] > 0)
            {
                return letter;
            }
        }

        return -1;
    }

    private static string CanonicalForm(int[] counts, int length)
    {
        var form = new char[length];
        var position = 0;

        for (var letter = 0; letter < counts.Length; letter++)
        {
            for (var i = 0; i < counts[letter]; i++)
            {
                form[position++] = (char)('A' + letter);
            }
        }

        return new string(form);
    }

    private static void Take(int[] counts, string canonicalForm, int direction)
    {
        foreach (var letter in canonicalForm)
        {
            counts[letter - 'A'] += direction;
        }
    }
}
