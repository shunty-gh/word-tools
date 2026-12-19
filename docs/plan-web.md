# Implementation plan — web app

The browser front end, over the same `Words.Core` as the CLI and the MAUI app.
[ADR 0009](./adr/0009-web-app-runs-the-engine-in-the-browser.md) records why it runs the
engine in the browser; [UI.md](../UI.md) governs the interface.

## Status

First version in progress on a branch. Nothing has been deployed by the workflow yet, and the
hosting setup below is unfinished.

## Shape

- `src/Words.Web` — Blazor WebAssembly, interpreted, no server and no service worker.
- `tests/Words.Web.Tests` — picked up by the existing test loop in CI.
- Personal words and search engine choice in `localStorage`.
- An About page carrying all three licence texts, as every front end must.
- `.github/workflows/pages.yml` — on every push to `main`, tests and publishes in parallel,
  then deploys if both pass. A manual run from another branch does everything but deploy.
- `ci.yml` publishes the app on pull requests, so trimming problems show before `main`.

The workflow does not install the `wasm-tools` workload. It is only needed for AOT; otherwise
it relinks the runtime, which took 49 KB off a 6 MB gzipped download when measured.

## Hosting setup, once

Order matters. A DNS record pointing at GitHub before the domain is claimed there lets
someone else publish a site on it.

1. **Verify `shunty.net`** in GitHub *account* settings > Pages > Add a domain. Create the TXT
   record it shows, `_github-pages-challenge-shunty-gh`, at Linode, then click Verify; DNS can
   take up to 24 hours. This covers immediate subdomains too. Leave the record in place.
2. **Repository Settings > Pages**: set the source to **GitHub Actions** and the custom domain
   to `words.shunty.net`.
3. **Then add DNS at Linode**: `words` CNAME `shunty-gh.github.io`.
4. **Enforce HTTPS** on the same settings page. It may take up to 24 hours to be offered,
   while DNS propagates and a certificate is issued.

On 2026-12-19 steps 2 and 3 were done; 1 and 4 remain. Verify the domain soon: until then, if
this repository ever stops using it, someone else can claim it while the DNS record stands.

The deploy job fails unless Pages is enabled with GitHub Actions as its source; fix the setting
and re-run it. An Actions deployment takes its domain from the settings and ignores any `CNAME`
file, so the one in the root of `main`, left by an earlier setting, can be deleted.

## Known limits

- The page freezes while the lexicon loads, and again on the first anagram search while the
  index is built. With the CPU throttled fourfold those took 2.2 s and 3.5 s.
- Not tried on a real phone, or in Safari or Firefox.
- Personal words stay in one browser and go when its site data is cleared.
- A personal word cannot be removed once added, short of clearing the site's data.
- Building answers from many letters is refused when it might freeze the page, which also
  refuses some searches that would have been fine. The engine only gives way when it finds an
  answer; having it do so between candidates would remove the need for the limit.
- No offline support.
- A deep link works, but Pages serves it through `404.html` with a 404 status. People will not
  notice; search engines will not index those addresses.
- Pages lets browsers cache every file for ten minutes. Just after a deployment a browser can
  mix old files with new and fail to start; reloading later clears it.
- Pages has a soft limit of 100 GB a month, about 17,000 first visits at 6 MB each.

## Next

1. Finish the hosting setup, deploy, and check the live site, including a deep link.
2. Try it on a real phone, and in Safari and Firefox.
3. Move loading to a Web Worker, if the phone shows it is needed.
