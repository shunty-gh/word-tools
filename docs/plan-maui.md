# Implementation plan — MAUI app

The desktop and mobile front end, over the same `Words.Core` the CLI uses. See
[plan-cli.md](./plan-cli.md) for the engine, and [CONTEXT.md](../CONTEXT.md) for vocabulary.

**[UI.md](../UI.md) governs the interface.** Usability first: platform conventions, standard
controls, obvious affordances, colour that carries no meaning on its own. Read it before
designing a screen.

## Decisions

**Mac Catalyst, iOS and Android.** Every platform listed in `TargetFrameworks` needs its
workload present merely to *build*, so one nobody is working on breaks `dotnet build` for
everyone and takes CI with it. Add a platform only alongside its CI job. Windows cannot be
built on macOS at all, which is the only reason it is absent.

Android shares the macOS runner rather than earning a Linux one: restore spans every
framework the project lists whichever one is being built, so each leg installs the same
workloads regardless. Splitting Android onto Linux would buy nothing until the project stops
multi-targeting.

**The anagram index has been reworked; the entries have not.** Retained memory is **160 MB**
with both indexes built, down from 223 MB. The remaining 140 MB was taken to be the entries
themselves, but an iPad measurement puts that in doubt. See "Memory" below.

**The web app runs the engine in the browser**, as WebAssembly
([ADR 0009](./adr/0009-web-app-runs-the-engine-in-the-browser.md)), so the mobile apps are not
the only memory-constrained target: phone browsers are another.

**No workload install was needed.** Mac Catalyst builds with the .NET 11 SDK as it stands.

## Structure

```
src/Words.Maui/
  Services/LexiconService.cs            loads the lexicon once, off the UI thread
  Services/AppDataPersonalWordStore.cs  personal words, same text format as the CLI
  Services/LookupSettings.cs            the chosen search engine, remembered
  ViewModels/SearchViewModel.cs         query, results, status
  ViewModels/AnswerLookup.cs            the Define and Synonyms links on a row
  MainPage.xaml                         the solver
  AboutPage.xaml                        licences — an obligation, not a courtesy
```

`MauiProgram` is the composition root, exactly as `Composition` is for the CLI: the engine
is handed its sources and never decides where entries come from.

Loading is started at startup rather than on first search, so it overlaps the first frame.
`LexiconService` hands out a single shared `Task<WordEngine>`, so a second caller arriving
mid-load waits rather than starting a second load.

The result list keeps the CLI's rule: when there are more answers than it will show, rank by
likelihood first and only then sort alphabetically, so the cap does not simply keep
everything beginning with A.

Two new dependencies, both standard for MAUI and source-generated rather than reflective:
`CommunityToolkit.Mvvm` for `[ObservableProperty]`/`[RelayCommand]`, and the MAUI packages
themselves. The MAUI project opts out of central package management, because its versions
come from `$(MauiVersion)`, which `Directory.Packages.props` cannot resolve.

## Visual design

Governed by [UI.md](../UI.md), which outranks any general advice about being distinctive.

**Ink on newsprint.** A crossword is a printed thing filled in by hand, and the single accent
is the blue of the pen you fill it in with. The palette is otherwise monochrome, so nothing
depends on hue: the primary action is the only *filled* button, and answer tags are words
rather than colours. The interface reads in black and white, as UI.md requires.

**The cell strip is the one bold idea.** The query is drawn beneath the input as squares of
the grid — letters you have filled, gaps you do not empty. It earns its place by doing a job:
it shows how long the answer will be, which otherwise has to be counted by eye. It is
read-only and flat, because static things must not look clickable. Everything around it is
deliberately quiet, and there is no animation anywhere.

**Answer tags.** A row carries a short word — `yours`, `name`, `phrase` — when there is
something worth knowing at a glance while filling a grid. Untagged answers are ordinary
single words, which is most of them.

**Answer links.** A row also carries **Define** and **Synonyms**, which open the chosen search
engine in the platform's browser — the two things a solver wants once they have the word, and
neither is in the lexicon ([ADR 0007](./adr/0007-answers-link-out-to-a-search-engine.md)).
They are outlined like the secondary buttons and simply smaller, so a border rather than a
colour is what says "pressable"; Search stays the only tinted thing on the screen. A
composition gets none, because several unrelated words have no shared definition, and the
answer itself wraps rather than truncates — it is the point of the row, so it is never what
gets cut off.

UI.md changed three things that were already built: Search is now the only filled button
where all four had been identical; every button is at least 44 points tall; and the empty
message was cut back, because the placeholder already teaches the syntax and each element
should do one job.

Colours live in `Resources/Styles/Colors.xaml` under role names; the styling is in
`Design.xaml`, merged after the template's `Styles.xaml` so it wins.

**The icon is Pattern Lens** — a search lens holding a three-by-three grid with one cell
filled in the accent blue, its handle resolving into a fountain-pen nib. Grid, search, and
the pen you fill it in with, which is the same idea the palette rests on. Concept boards and
the reasoning are in [docs/icon-concepts](./icon-concepts/README.md); the production sources
are clean SVG in `Resources/AppIcon` and `Resources/Splash`, using only the primitives MAUI's
resizetizer supports. Checked on a phone home screen: nothing is clipped by the icon mask,
and it reads at that size against Apple's own icons.

**The app's identity was still the template's** and is now settled: `ApplicationTitle` was
`Words.Maui`, which is what the home screen displayed, and `ApplicationId` was
`com.companyname.words.maui`. They are now `Words` and `uk.co.shunty.words`. Worth doing
before distribution rather than after — the identifier is how the OS and any store know the
app, and it also determines where per-app data lives, so changing it later orphans a saved
personal word list.

**No display typeface is bundled** — that is a repo asset with licensing implications, and
this project has been careful about exactly that. Say if you want one and I will check terms
first.

## Memory

| Stage | Retained | Before the anagram rework |
| --- | ---: | ---: |
| Entries loaded | 140 MB | 140 MB |
| + length index (pattern queries) | 147 MB | 147 MB |
| + anagram index (anagram queries) | **160 MB** | 223 MB |

**The anagram index went from 77 MB to 14 MB.** Most of that 77 MB was never the keys: it
was 437,476 separate `Entry[]` arrays, the majority holding a single entry and each carrying
an object header, plus the `List<Entry>` used to build every one. It is now one array of
entries sorted by canonical form, with the canonical forms concatenated into a single `char`
buffer and found by binary search — see `AnagramIndex`.

The cost is roughly **double the per-lookup time**: 19 span comparisons instead of one hash.
Warm queries went from 211 ns to 256 ns for a single lookup, and from 146 µs to 251 µs for
the 3,276 lookups of three blanks. Against a 10 ms target that is not worth defending.

A packed letter-count key would be smaller again, but the lexicon contains an entry with
**sixteen of one letter** — "Buffalo buffalo Buffalo buffalo buffalo buffalo Buffalo
buffalo" — so no fixed bit width is obviously safe, and a collision would mean wrong answers
rather than slow ones.

### What remains

By the desktop figures the entries themselves are still **140 MB**, which is 293 bytes each for an average of 11
characters of display form and 11 of search key. The cost is object overhead: each entry is
a heap object holding two more. Flattened into shared `char[]` buffers with offsets, the
same data is about **27 MB**, which would put the whole app near 60 MB.

That change is contained but not free. `Words.Cli` and `Words.Maui` never name `Entry` — the
only front-end contact is three member names read off `Match.Components` — and `SearchKey`
never escapes the engine. So the work lands in `Words.Core`, in the tests that construct
entries, and awkwardly on `ILexiconSource`, which hands over `IReadOnlyList<Entry>`: copying
those into flat arrays would make *peak* load memory worse unless that seam changes too, and
that seam exists to keep a remote source possible ([ADR 0006](./adr/0006-lexicon-loads-from-ordered-sources.md)).

**The case for flattening rests on the mobile apps and the web app together.** The web app
holds the same entries in a browser tab, where the managed heap measured 95 MB in desktop
Chrome ([ADR 0009](./adr/0009-web-app-runs-the-engine-in-the-browser.md)). The Android app has
been measured on a real phone and the iOS app on an iPad, below; the web app's memory has not
been measured on either.

### Measured on devices

Taken in August 2026 from Release builds, before the move to .NET 11 and the later changes to
`AnagramComposer`. Treat them as a guide to scale, not as current baselines.

**Galaxy S22 Ultra**, 12 GB, Android 16. Total PSS from `adb shell dumpsys meminfo`, which also
counts the runtime, UI, mapped code and graphics, so it is not comparable with the retained
figures above:

| Stage | PSS |
| --- | ---: |
| Lexicon loaded, foreground | 258 MB |
| After a pattern query | 271 MB |
| After the first anagram | 306 MB |
| After a second anagram | 324 MB |
| Backgrounded | 277 MB |
| After a `RUNNING_CRITICAL` trim | 274 MB |

**iPad Pro 12.9-inch, 4th generation**, 6 GB, iPadOS 26.5.2. `phys_footprint`, which is what
jetsam enforces, beside the managed heap, each read after a forced collection:

| Stage | Footprint | Managed heap |
| --- | ---: | ---: |
| Launched, no lexicon | 22.5 MB | 0.8 MB |
| After a pattern query | 148.5 MB | 78.4 MB |
| After the first anagram | 190.1 MB | 95.0 MB |
| After a second anagram | 194.7 MB | 95.3 MB |

What they say:

- **Neither device was under pressure**, and the phone's process survived being backgrounded.
- **Android gets almost nothing back when it asks.** Its remaining option is to kill the
  process, which costs the user a reload and an index rebuild. A 4 GB phone is where that is
  likely, and is the main argument for flattening; none has been tried.
- **The 140 MB for the entries is in doubt.** The iPad's whole managed heap was 95 MB with both
  indexes built. Re-take the desktop figures by the same method before relying on the 27 MB
  estimate, which was derived from it.
- **Footprint grows faster than the heap**: the anagram index added 16.6 MB of heap but 41.6 MB
  of footprint. A saving in the entries may therefore be worth more than its size suggests.

**To repeat the iPad measurement**, the app has to record its own footprint: `task_info` with
`TASK_VM_INFO` gives `phys_footprint`. Write it to a file and fetch that with `xcrun devicectl
device copy from`, because the device log cannot be streamed to a Mac. `devicectl` wants the
identifier from `devicectl list devices`, not the UDID that `xctrace` and provisioning use. A
simulator or emulator cannot stand in, as both run on the Mac's RAM without a device's limits.

## Status

**The app works end to end**, driven and checked on screen: `c.t` in crossword mode returns
the same 9 answers as the CLI in 101 ms; `listen` in anagram mode returns the same 10,
including the phrase `lets in` and the possessive `inlet's`; the mode switch dims the
inactive side; About renders both licences and navigates back.

The first anagram of a session took 738 ms against the CLI's ~270 ms, because the lazy
anagram index is built on first use in a Debug build. It is not only a Debug cost: a Release
build on a Galaxy S22 Ultra in August 2026 took 986 ms for the first `listen` and 13 ms for the
next, nearly all of the difference being the index. Building it during `BeginLoading()` would
hide that, at the price of every session paying for an index a crossword-only user never needs.

**Personal words and query options are done**, and verified on screen: adding
`quzzlewump` through the prompt, then searching for it, returns it. Options are behind a
self-rolled disclosure — order, only-my-words, include-rude, and the compose bounds, which
appear only while composing.

**Answer links are built but not yet driven on screen.** Define and Synonyms sit on each
answer row, and the engine behind them is chosen under Options — Google by default, with
Bing, Brave, DuckDuckGo, Ecosia, Startpage and Yahoo — and remembered in `Preferences` by
name. `WebSearchEngine` in `Words.Core` builds the address and is covered by tests; what has
not been checked is the part only a device can answer: that the browser actually opens on Mac
Catalyst, iOS and Android, that the row is not too crowded at phone width, and that the
Android `<queries>` element does its job on API 30 and later.

Adding a word calls `LexiconService.Invalidate()`, so the next search reloads and picks it
up. That search cost **1,593 ms** in Debug, being a full reload plus an anagram index
rebuild. Acceptable for an occasional action, but if adding words becomes routine it is the
obvious thing to make incremental — a single entry could be merged into the loaded lexicon
rather than discarding it.

**Android is enabled and verified on screen**, on a Pixel 10 emulator: `c.t` returns the same
9 answers in 169 ms and `listen` the same 10, `lets in` and `inlet's` included; the cell strip,
the mode switch, the tags and About all render, and the system back gesture leaves About.
The first anagram of a session cost 2,124 ms, then 1,150 ms on a warmer run — the same lazy
index build seen on Mac Catalyst, exaggerated by an emulator and a Debug build.

Two things Android surfaced, both now fixed:

- **The placeholder was cut off** at phone width — `Your letters, with . for each one you
  don't know` lost `know` entirely, with no ellipsis, so the one element meant to teach the
  syntax trailed off mid-sentence. Both placeholders are now short enough to fit, which cost
  the `RED.ERRING` example. They are shared copy, so the Apple targets changed too.
- **The template asked for `INTERNET` and `ACCESS_NETWORK_STATE`**, which an entirely offline
  app cannot justify on an install screen. Both are gone; the Release manifest now requests no
  permissions at all. Debug still shows `INTERNET`, injected by the debug build for the
  debugger, not by the manifest.

**Every answer can be looked up on the web**, through a `Define` and a `Synonyms` button on
its row. Neither is answered by the app: the lexicon holds no definitions, so both open a
search in the default browser, in whichever engine the user picked under Options — Google
unless they say otherwise, and remembered from then on. The URLs are built in `Words.Core`
(`WebSearchEngines`), not in the app, because the web front end will need exactly the same
thing.

Two things worth knowing about that:

- **It needs no permission.** Handing a URL to the system browser is not the app going online
  — the browser does the fetching — so the Release manifest still requests nothing, and it
  must stay that way. Do not add `INTERNET` back on account of these buttons.
- **The browser is the system's own** (`BrowserLaunchMode.External`), not an in-app tab. The
  ask was a link out; an in-app tab leaves the user unsure whether back dismisses the page or
  the app.

Untested on screen: this was written where no .NET SDK could be installed, so the buttons,
the chooser and the browser hand-off have not yet been driven on Mac Catalyst or Android.
Only the URL building is covered by tests. Drive it before treating it as done.

Next, roughly in order:

1. Drive the answer links on screen — Mac Catalyst, then an Android emulator on API 30 or
   later, which is where the `<queries>` element matters — and check the row at phone width.
2. Re-take the desktop memory figures by the method used on the iPad, then decide on the
   flattened store. A 4 GB Android phone would be the telling device to try.
3. Windows, if it is wanted, which needs a Windows runner and cannot be built on macOS.
4. Possibly: merge a personal word into the loaded lexicon instead of reloading.
