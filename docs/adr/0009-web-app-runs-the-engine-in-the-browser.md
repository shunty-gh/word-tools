# The web app runs the engine in the browser, as static files

The web front end is Blazor WebAssembly: `Words.Core` and the whole lexicon are downloaded
and every query runs on the user's own device. What gets hosted is a folder of static files,
on GitHub Pages at `words.shunty.net`.

This supersedes the API-backed plan recorded in the update to
[ADR 0002](./0002-streaming-query-results.md). That plan kept the lexicon out of the browser,
at the price of a service to run, pay for, secure and keep up, for an app whose data never
changes between releases. Running in the browser needs none of that. Queries never leave the
device, and the engine is reused exactly as the CLI and the MAUI app use it.

The doubt was whether a browser could carry half a million entries. A spike said it can.

## Interpreted, not AOT

Measured in headless Chrome on an M5 Max, Release builds:

| | Interpreted | AOT |
| --- | ---: | ---: |
| Download, gzipped | 5.9 MB | 9.9 MB |
| Lexicon load | 508 ms | 297 ms |
| First anagram index | 818 ms | 721 ms |
| Slowest sample query | 34 ms | 13 ms |
| Managed heap | 95 MB | 75 MB |

AOT adds 4 MB to the download and saves about 300 ms of work after it. On most connections
that is a loss, and the queries are already too quick to notice. Interpreted with the CPU
throttled fourfold, as a stand-in for a slower device, the load took 2,156 ms, the index
3,507 ms and the slowest query 127 ms.

## Consequences

**Loading and indexing block the page.** .NET on WebAssembly has one thread here and both are
synchronous, so nothing repaints until they finish. A Web Worker would fix that, at the cost
of a second runtime to start and a message protocol in front of the engine. It is deferred
until real phones show it is needed; none has been tried, and nor have Safari or Firefox.

**The chunked yield in queries matters for responsiveness again**, which is the original
argument of ADR 0002.

**Phone browsers are now a memory-constrained target**, alongside the mobile apps.

**Personal words and the chosen search engine live in `localStorage`.** They belong to one
browser on one device, do not sync, and go when site data is cleared. Syncing them remains
the job of a future source ([ADR 0006](./0006-lexicon-loads-from-ordered-sources.md)).

**There is no service worker**, so the app is not installable and does not promise to work
offline. One would keep serving a cached version after a new one is deployed, a problem not
worth taking on in a first version.

**Every push to `main` deploys.** A static site has no installed copies to support, so it is
not tied to the `v*` tags that release everything else.
