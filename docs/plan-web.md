# Implementation plan — web app

The browser front end, over the same `Words.Core` as the CLI and the MAUI app.
[ADR 0009](./adr/0009-web-app-runs-the-engine-in-the-browser.md) records why it runs the
engine in the browser; [UI.md](../UI.md) governs the interface.

## Status

First version deployed on 2026-12-19, and live at <https://words.shunty.net>. Checked there in
desktop Chrome, and by hand in Safari and in Brave on a Samsung Galaxy S22 Ultra over mobile
data, where the couple of seconds it takes to load is acceptable.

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

All four were done on 2026-12-19.

The deploy job fails unless Pages is enabled with GitHub Actions as its source; fix the setting
and re-run it. An Actions deployment takes its domain from the settings, so the
repository needs no `CNAME` file.

## Known limits

- The page freezes while the lexicon loads, and again on the first anagram search while the
  index is built. With the CPU throttled fourfold those took 2.2 s and 3.5 s.
- Not tried in Firefox, on an iPhone, or on a slower phone.
- Personal words stay in one browser and go when its site data is cleared.
- A personal word cannot be removed once added, short of clearing the site's data.
- Building answers from a very long set of letters can run for minutes. The page stays
  responsive and the search can be stopped.
- No offline support.
- A deep link works, but Pages serves it through `404.html` with a 404 status. People will not
  notice; search engines will not index those addresses.
- Pages lets browsers cache every file for ten minutes. Just after a deployment a browser can
  mix old files with new and fail to start; reloading later clears it.
- Pages has a soft limit of 100 GB a month, about 17,000 first visits at 6 MB each.

## Next

1. Try it in Firefox and on an iPhone.
2. Move loading to a Web Worker, if a slower phone shows it is needed.
