using Words.Core;
using Words.Web.Search;
using Words.Web.Services;

namespace Words.Web.Tests;

/// <summary>Storage shared by several stores, as browser tabs share theirs.</summary>
internal sealed class FakeStorage : IBrowserStorage
{
    public Dictionary<string, string> Values { get; } = [];

    public bool RefusesReads { get; set; }

    public bool RefusesWrites { get; set; }

    public string? Read(string key) =>
        RefusesReads ? throw new StorageException("refused") : Values.GetValueOrDefault(key);

    public void Write(string key, string value)
    {
        if (RefusesWrites)
        {
            throw new StorageException("refused");
        }

        Values[key] = value;
    }

    /// <summary>As <c>appendLine</c> in browser.js does.</summary>
    public Task AppendLineAsync(string key, string line)
    {
        var stored = Read(key) ?? string.Empty;
        var gap = stored.Length == 0 || stored.EndsWith('\n') ? string.Empty : "\n";
        Write(key, $"{stored}{gap}{line}\n");

        return Task.CompletedTask;
    }
}

/// <summary>A browser that always has time, unless a test makes it wait.</summary>
internal sealed class FakePacing : IBrowserPacing
{
    public Func<Task> Paint { get; set; } = () => Task.CompletedTask;

    public Func<Task> Yield { get; set; } = () => Task.CompletedTask;

    public Task PaintAsync() => Paint();

    public Task YieldAsync() => Yield();
}

internal sealed class FakeSource(params string[] displayForms) : ILexiconSource
{
    public string Name => "test";

    public int Loads { get; private set; }

    public bool Fails { get; set; }

    public ValueTask<IReadOnlyList<Entry>> LoadAsync(CancellationToken cancellationToken = default)
    {
        Loads++;

        return Fails
            ? throw new InvalidDataException("broken")
            : new([.. displayForms.Select(d => Entry.Create(d, 50, Sources.Esdb))]);
    }
}

/// <summary>A search session over a small lexicon, with everything it talks to in reach.</summary>
internal sealed class Harness
{
    public Harness(params string[] displayForms)
    {
        Source = new FakeSource(displayForms);
        Words = new StoredPersonalWords(Storage);
        Lexicon = new LexiconService(Source, Words, Pacing);
        Session = new SearchSession(Lexicon, Words, new LookupSettings(Storage), Pacing)
        {
            // Yields at every answer, so a test can step in part-way through a search.
            LongestHold = TimeSpan.Zero,
            ProgressInterval = TimeSpan.Zero,
        };
        Session.Changed += () => Statuses.Add(Session.Status);
    }

    public FakeStorage Storage { get; } = new();

    public FakePacing Pacing { get; } = new();

    public FakeSource Source { get; }

    public StoredPersonalWords Words { get; }

    public LexiconService Lexicon { get; }

    public SearchSession Session { get; }

    public List<string> Statuses { get; } = [];

    public IEnumerable<string> Answers => Session.Answers.Select(a => a.Answer);
}
