# End-to-end smoke suite: the newsroom flow

A Playwright suite that walks the newsroom flow in a real browser on the [SeoFlow playground](../samples/SeoFlow),
so problems that only show in the browser or on the public pages are found the next morning, not weeks later.

| Step | Module | How |
| --- | --- | --- |
| The desk (acme-admin) signs in | Platform, identity | the client's sign-in page and the identity service's form |
| A post kind of the suite's own, `e2e.smoke-story` (URL prefix `smoke-stories`), listed on the Fields page | DynamicFields | API, then the Fields page |
| The writer writes the story, with a lead image, its slugs and an Arabic translation | Content, Storage | API, acting as the writer with **Act as** |
| The desk accepts, approves and publishes it | Content | API |
| The writer arranges the design (lead image, summary, byline, date) and publishes it | ContentDesigner | API, acting as the writer |
| The writer's post page and studio open without errors | Content, ContentDesigner | the browser, **Act as** on the Act as page, then **Return to me** |
| The public page, in English and in Arabic (right to left) | Site, Seo | the browser, through the site's gateway |

On each public page it checks:

- **the head**: `lang` and `dir`, the title, the description, one canonical (the page's own address), `hreflang` for
  `en`, `ar` and `x-default`, the `amphtml` link, Open Graph, and that the page is indexable;
- **the body**: one `h1` with the headline, the story text, and alternative text on every image;
- **the JSON-LD**: the page has exactly one `<script type="application/ld+json">`, in its head, on the web page and on the
  AMP page; it parses; the `NewsArticle` has the page's headline, description, address, language, date, image and author;
  the `BreadcrumbList` ends at the page; nothing empty is written, the text has its letters (no `\u06…` escapes) and no `<`;
- **accessibility**: axe-core with the WCAG 2.0 and 2.1 A and AA rules; a serious or critical violation fails;
- **AMP**: the AMP page (`/amp/{language}/…`) passes the official validator (`amphtml-validator`, through
  ContentDesigner's own `tools/amp-validator`, so both suites check with the same pinned version).

Each run writes a new story (its title carries a time stamp), so it can run again and again on the same data. The
kind, the press `e2e-press`, the category `e2e-world`, the public folder `e2e-smoke` and the writer's standing grants are
made once and reused.

## When it runs

Not on every pull request (only those that change `e2e/` or the workflow): it builds the platform and ten modules from their default branches and tests them together.
[`.github/workflows/e2e-smoke.yml`](../.github/workflows/e2e-smoke.yml) runs it **every night** (02:30 UTC) and **on
demand** (Actions → E2E smoke → Run workflow). On demand, `refs` tests other branches, for example
`Module.Content=fix/render Platform=feat/x`. The Playwright report, the traces of failed steps and the playground's log
are kept as the run's artifact `e2e-smoke-report`.

## Running it yourself

You need the .NET 10 SDK, Node 20 or newer, Docker, and `GITHUB_PACKAGES_TOKEN` (see the [main README](../README.md#building)).

1. **A workspace**: the platform and the modules next to each other, built. `scripts/workspace.sh` clones whatever is
   missing (default branches) and builds every module; a checkout already there is built as it is, so you can point
   one at your branch first.

   ```bash
   e2e/scripts/workspace.sh ../e2e-workspace
   ```

2. **The suite and the AMP validator**:

   ```bash
   npm ci --prefix e2e
   npm ci --prefix ../e2e-workspace/Module.ContentDesigner/tools/amp-validator
   npx --prefix e2e playwright install chromium
   ```

3. **The playground**, on its own data volume (`seoflow-e2e`), so your usual playground data stays as it is. It takes
   the playground's fixed ports (5070, 5080, 5085, 5090, 5095): stop other playgrounds first.

   ```bash
   e2e/scripts/playground.sh ../e2e-workspace          # waits until every part answers
   ```

   Before it starts, it rebuilds every module whose Debug build is out of date (no build, HEAD moved since its last
   build, or a source file newer than the build), so a `git pull` in a module is live without building it by hand.
   `--no-rebuild` only lists those modules and starts with their old builds. It refuses to start while something
   else answers on the identity port (5090): another playground would answer its checks in its place.

   or by hand (PowerShell):

   ```powershell
   dotnet run --project samples/SeoFlow/playground --launch-profile dev -p:Workspace=../e2e-workspace/ -- --Playground:Volume=seoflow-e2e
   ```

4. **The suite**:

   ```bash
   cd e2e
   E2E_WORKSPACE=../../e2e-workspace npx playwright test
   npx playwright show-report        # what failed, with screenshots and traces
   ```

   In PowerShell: `$env:E2E_WORKSPACE = '../../e2e-workspace'; npx playwright test`.

`E2E_WORKSPACE` defaults to the folder that holds this repo (the playground's own default workspace). The suite signs
in as `acme-admin@modular.local` with the password the platform checkout's identity settings
(`appsettings.Development.json`) seed; it never prints it. Everyone else is reached with **Act as**, never with a
password.

For a check as the **platform admin** (`admin@modular.local`, platform role, member of no tenant), use
`signInPlatformAdmin()` from `lib/auth.ts`: it asks the identity service for a platform token (`tenant=~platform`, no
tenant claim). `signIn` with the default tenant fails for that account with `access_denied` ("not a member of tenant
'acme'"). A tenant-scoped route still needs the tenant, so send `X-Tenant: acme` with the platform token, e.g.
`GET /api/dynamicfields/engine` (acme-admin gets 403 there). `E2E_IDENTITY_URL`, `E2E_API_URL`, `E2E_CLIENT_URL` and `E2E_SITE_URL` change the addresses.

The AMP validator's rules are JavaScript from `cdn.ampproject.org`, downloaded once into
`Module.ContentDesigner/tools/amp-validator/.cache`. Where that host can't be reached, the AMP steps fail with "Could
not fetch the AMP validator"; `node <that folder>/validate.mjs --fetch-only` fills the cache once it can be, and
`npx playwright test --grep-invert "AMP:"` runs the rest.

## Layout

```
e2e/
  tests/newsroom.spec.ts   the flow and the public page checks
  lib/env.ts               addresses, the workspace, the dev account
  lib/auth.ts              sign-in (authorization code + PKCE; a tenant or the platform) and the Act as token exchange
  lib/newsroom.ts          the flow's API steps: tenant setup, the kind, the post, the review, the design
  lib/image.ts             the lead image (a PNG drawn in code) and its upload to a public folder
  lib/ui.ts                the browser steps: sign-in, opening pages, Act as
  lib/amp.ts               the AMP validator, through ContentDesigner's runner
  scripts/workspace.sh     clone and build the workspace
  scripts/playground.sh    rebuild out-of-date modules, start the playground and wait for it
  scripts/modules.sh       the workspace's checkouts and the out-of-date check (sourced by the two above)
```

## When it fails

Open the report (`npx playwright show-report`, or the run's artifact): every failed step has a screenshot and a
trace. The steps run in order on one page, so after a failure the later steps are skipped. Common causes:

- **"No platform checkout in the workspace"**: set `E2E_WORKSPACE`.
- **Aspire hangs at "Starting"**: Docker may be out of network address pools (too many leftover networks). Look at
  `docker network ls` before pruning anything other sessions may use.
- **A step's API call fails**: the error names the route and the answer; the module's README describes the route.
