# words

A crossword and anagram solver for British puzzles.

One engine answers letter-shaped questions about a fixed body of English words. Three front
ends share it: the command line, a MAUI app (macOS, iOS, Android) and a web app.

> **Status: the command line is complete** and the MAUI app works end to end. The web app is
> live at <https://words.shunty.net>. See the plans for the [command line](docs/plan-cli.md),
> [MAUI app](docs/plan-maui.md) and [web app](docs/plan-web.md).

## What it does

**Crossword solver.** Give it the letters you have and the gaps you don't:

```console
$ words pattern A.....R.E.T
autocorrect

$ words pattern RED.ERRING
red herring
```

A pattern's length fixes the answer's length exactly. **`.` and `?` both mean exactly one
letter** — note that this is **not** a regular expression, where `?` would mean "zero or
one". Character classes work too: `[aeiou]` for a vowel, `[^s]` for anything but an `s`.

Prefer `.`: it is not a shell wildcard, so it needs no quotes. `?` and `[abc]` are, so
quote those — in zsh an unquoted `A??D` aborts before the program even starts.

```console
$ words pattern "C[aeiou]T"
cat
cit
cot
cut
```

Grids have no spaces, so a phrase answer matches straight through it — which is why
`RED.ERRING` finds `red herring`.

**Anagram solver.** Give it your letters, using `.` or `?` for one you don't know yet:

```console
$ words anagram listen
elints
enlist
inlet's
inlets
Intel's
lets in
listen
silent
tinsel

$ words anagram trisec.
atresic
cistern
credits
cretins
...
```

Here `.` is a blank: an unknown letter with no fixed position. It is always used, so an
answer's length is the letters you gave plus the blanks — up to three. Case, accents,
spaces, hyphens and apostrophes in your input are all forgiven, so a phrase can be pasted
straight in.

**Multi-word answers** with `--compose`:

```console
$ words anagram notaproblem --compose
amble pronto
aplomb tenor
...
```

Composed answers are built from ordinary single words, never phrases or proper nouns, and
use two words by default (`--components 3` for three). Only the most likely 200 are shown,
unless you pass `--limit`.

## Options

Both solvers accept `--json`, `--limit n` (`0` for all), `--sort alpha|score|length`,
`--source esdb|nediger|personal` and `--include-racy`. Commands have short aliases: `pat`,
`anag`, `lex`.

Exit codes follow grep, so the solver scripts cleanly: **0** answers found, **1** none,
**2** something wrong with the request, **130** interrupted.

## Your own words

```console
$ words add "bletchley park"
$ words add jabberwock --score 40
```

Personal entries are merged into the lexicon on every query, and `--source personal` limits
results to them. The file is plain text you can edit by hand — one entry per line with an
optional `;score` — at `~/Library/Application Support/words/personal.txt` on macOS,
`~/.config/words/personal.txt` on Linux, `%APPDATA%\words\personal.txt` on Windows.

The same `?` therefore means two different things — a *cell* in a pattern, a *blank* in an
anagram. That is what solvers already type, so the character is shared even though the
concepts are not. [CONTEXT.md](CONTEXT.md) is the glossary.

> **Quoting.** `?` and `[abc]` are shell glob characters: in zsh an unquoted pattern fails
> before the program even starts, while in bash it silently works, so the same command
> behaves differently on different machines. Quote those, or use `.` and skip the quotes.

## Installing

**From a release** — the easiest route. Every
[release](https://github.com/shunty-gh/word-tools/releases) carries a self-contained binary
for Linux, macOS and Windows on both Intel and ARM. Nothing else is needed, not even .NET:
unpack the archive and run `words`.

**As a standalone binary you build yourself** — same result, from source. NativeAOT cannot
cross-compile, so this must run on the machine you want the binary for:

```bash
dotnet publish src/Words.Cli -c Release -r osx-arm64 -o out   # or linux-x64, win-x64
./out/words pattern RED.ERRING
```

**As a .NET tool** — needs the .NET SDK, but installs onto your PATH:

```bash
dotnet pack src/Words.Cli -c Release -o nupkg
dotnet tool install -g --add-source ./nupkg Shunty.Words
words pattern RED.ERRING
```

## Building

Requires the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/shunty-gh/word-tools.git
cd word-tools
dotnet build
dotnet test

dotnet run --project src/Words.Cli -- lexicon info
```

`lexicon info` reports what the lexicon contains and how long it takes to load.

The web app runs entirely in the browser, lexicon included, so there is no server to start
beyond the development one:

```bash
dotnet run --project src/Words.Web
```

### Releasing

Push a `v*` tag. The [release workflow](.github/workflows/release.yml) builds a binary on a
runner of each platform — NativeAOT cannot cross-compile — archives each one with `LICENSE`,
`NOTICE` and this README, packs the `dotnet tool` package, and opens a **draft** GitHub
Release with all of it attached. Read the notes, then publish.

**The tag sets the version.** `v0.2.0` produces `0.2.0` binaries and a
`Shunty.Words.0.2.0.nupkg`; the `<Version>` in `Words.Cli.csproj` is only what local and
dispatch builds use. Running the workflow by hand from the Actions tab builds and uploads
the same artefacts without publishing anything, which is the way to test a change to it.

The same tag builds a signed **Android APK** and attaches it too, once a keystore is
configured — and the Mac Catalyst package is a local script. Both are set up in
[docs/releasing-the-apps.md](docs/releasing-the-apps.md). Neither is in a store yet.

The web app is not part of a release. The [Pages workflow](.github/workflows/pages.yml)
deploys it on every push to `main`; [docs/plan-web.md](docs/plan-web.md) covers the hosting.

## The lexicon

500,451 entries, merged from two word lists and committed to the repository, so builds need
no network and are reproducible.

| Source | Entries | Contributes |
| --- | ---: | --- |
| [ESDB](https://github.com/en-wl/wordlist) (formerly SCOWL), 2026.02.25 | 250,543 | systematic vocabulary, inflections, a frequency signal |
| [Nediger](https://codeberg.org/bewilderingly/Nediger-list), 2026-08-13 | 350,291 | phrases, proper nouns, crossword-shaped entries |

ESDB is generated for **both British spellings** — `-ise`/traditional and `-ize`/Oxford —
because `REALISE` and `REALIZE` are different letter multisets and a solver that knows only
one is simply wrong. 213,612 entries are phrases; 1,257 are flagged as potentially racy and
excluded by default.

To rebuild after changing anything in `data/sources/`:

```bash
dotnet run --project src/Words.Cli -- lexicon build data/sources -o data/lexicon.gz
```

A rebuild from unchanged inputs is byte-identical by design, so any diff means an input
really changed.

### Attribution

Both word lists are permissively licensed, and both notices must travel with anything
distributed. `words licence` prints them; the texts are embedded in the binary so it works
wherever the program does.

- **Nediger** — MIT, © 2026 bewilderingly. See `data/sources/nediger-LICENSE.txt`.
- **ESDB** — © 2000–2026 Kevin Atkinson, which permits distributing word lists created from
  it provided the notice is included. See `data/sources/esdb-COPYRIGHT.txt`.

These are separate from this project's own licence, below, and are not covered by it.

## Layout

```
src/Words.Core/              the engine — model, lexicon, indexes, queries
src/Words.LexiconBuilding/   merges word lists into the artefact
src/Words.Cli/               the `words` executable
src/Words.Maui/              the desktop and mobile app
src/Words.Web/               the web app, Blazor WebAssembly
tests/                       xUnit, plus a BenchmarkDotNet project
data/sources/                the pinned word lists and their licences
data/lexicon.gz              the built artefact, committed
docs/adr/                    why things are the way they are
```

`Words.Core` has no console, file-system or UI dependencies, which is what lets the CLI,
MAUI app and web app share it unchanged.

## Design notes

The decisions worth knowing about are recorded as ADRs:

- [0002](docs/adr/0002-streaming-query-results.md) — queries stream results rather than
  returning a list
- [0003](docs/adr/0003-pattern-language-not-regex.md) — a restricted pattern language, not
  regular expressions
- [0004](docs/adr/0004-scowl-nediger-lexicon.md) — why these two word lists
- [0005](docs/adr/0005-clue-databases-deferred.md) — why clue databases are out of scope
- [0006](docs/adr/0006-lexicon-loads-from-ordered-sources.md) — why the lexicon loads from
  an ordered set of sources
- [0007](docs/adr/0007-answers-link-out-to-a-search-engine.md) — why answers link out to a
  web search rather than carrying definitions
- [0008](docs/adr/0008-apache-2-licence.md) — why Apache 2.0, and why it stops at the code
- [0009](docs/adr/0009-web-app-runs-the-engine-in-the-browser.md) — why the web app runs the
  engine in the browser rather than calling a service

## Licence

Free to use, modify and redistribute under the **Apache License 2.0** — see
[LICENSE](LICENSE). © 2026 Steven Hunt.

That covers this project's code. It does **not** cover the bundled word lists: ESDB and
Nediger are third-party, permissively licensed, and stay under their own terms, which
neither this project nor anyone redistributing it can change. [NOTICE](NOTICE) sets out the
boundary and carries both attributions; if you redistribute this, that file travels with
it. `words licence` prints everything — this licence and both word lists' — from the binary
itself.
