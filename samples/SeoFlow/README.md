# SeoFlow: the SEO flow, end to end

The modules of the SEO flow working together: Content's posts and publish gate, DynamicFields' post kinds and displays,
the ContentDesigner studio, Module.Seo's policy, checks, panel, keyword links and link graph, Keywords' concepts,
Taxonomies' terms, Module.Ai's "Suggest with AI", Storage's images, Impersonation's "Act as", and Module.Site's public
site behind its own gateway.
This folder has two parts:

- [`playground/`](playground): an Aspire AppHost that runs the platform with those modules, from their own
  checkouts, so you can walk the flow in the browser.
- [`tests/SeoFlow.Golden.Tests`](tests/SeoFlow.Golden.Tests): golden files for every starter display in every device,
  in English and Arabic, plus the SEO rules every post page keeps. CI runs them.

It is not a module, and nothing here ships.

## The playground

### The workspace

The playground builds the platform from source and loads each module from the Debug build of its checkout. All of them
sit next to each other in one folder, the *workspace*. By default that is the folder holding this repo:

```
<workspace>/
  Platform/                  ModularBlazor.Platform
  Module.Content/            ModularBlazor.Module.Content
  Module.DynamicFields/      ModularBlazor.Module.DynamicFields
  Module.ContentDesigner/    ModularBlazor.Module.ContentDesigner
  Module.Seo/                ModularBlazor.Module.Seo
  Module.Keywords/           ModularBlazor.Module.Keywords
  Module.Taxonomies/         ModularBlazor.Module.Taxonomies
  Module.Ai/                 ModularBlazor.Module.Ai
  Module.Storage/            ModularBlazor.Module.Storage
  Module.Site/               ModularBlazor.Module.Site
  Module.Impersonation/      ModularBlazor.Module.Impersonation
  Samples/                   this repo
```

Build each module checkout (`dotnet build` at its root). Then run:

```bash
cd samples/SeoFlow/playground
dotnet run --launch-profile dev                       # with Module.Seo
dotnet run --launch-profile without-seo               # the same platform without it
dotnet run -p:Workspace=D:/src/modularblazor/         # another workspace
```

`Playground:<Name>=<path>` points one module at another checkout, for example a fix branch:
`Playground__ContentDesigner=D:/src/ContentDesigner-fix dotnet run --launch-profile dev`. The AppHost stops with a clear
message when a build is missing.

**After a `git pull` (or any edit) in a module, build it again before starting the playground.** `dotnet run` builds
only the platform; each module runs from whatever Debug build its checkout already has, so a pulled fix is not live
until that module is built, and nothing says so. Either build the changed checkouts yourself, or start the playground
with [`e2e/scripts/playground.sh`](../../e2e/scripts/playground.sh) (Git Bash on Windows), which does it for you:

```bash
e2e/scripts/playground.sh ..                    # the workspace; rebuilds out-of-date modules, then starts and waits
e2e/scripts/playground.sh .. "" --no-rebuild    # only name the out-of-date modules, start with their old builds
```

A module is out of date when it has no build, when its HEAD moved since the script last built it, or when a source file
under `src/` (or a build file at its root) is newer than its build. Up-to-date modules are left alone, so the check
costs nothing when nothing changed. The script starts the playground on its own data volume (`seoflow-e2e`); see
[e2e/README.md](../../e2e/README.md). A module pointed elsewhere with `Playground:<Name>` is not checked.

Module.Ai needs a model. By default the playground starts a fake Ollama on port 5095 (`FakeOllama.cs`). It answers from
the post's own words and says so in every reason, so "Suggest with AI" runs with no GPU or model download.
`Playground:Ai=http://localhost:11434` uses a real Ollama instead, and `Playground:Ai=off` leaves Module.Ai out.

It uses the fixed ports of every module playground (identity 5090, WebApi 5080, Blazor client 5070, the fake model 5095)
and 5085 for the site's gateway, so stop other playgrounds first, and stop this one when you are done. Data stays in the
Docker volume `seoflow-playground-data` and in `playground/.data` (module catalogs and Storage's blobs).

The public site is at `http://acme.localhost:5085/`, acme's host name. The gateway there sends pages to Module.Site and
removes any `X-Tenant`, as a deployment's gateway does.

| Option | What it does |
| --- | --- |
| `--Playground:Seo=off` | a deployment without Module.Seo |
| `--Playground:Indexable=false` | an environment search engines may not index |
| `--Playground:ListPageSize=2` | short list pages, to walk `?page=` with few posts |
| `--Playground:Volume=<name>` | another data volume, to keep the default one as it is |

### People and grants

The identity service seeds `admin@`, `acme-admin@` and `editor@` (Erin Editor). The playground adds `writer@` (Wafa
Writer) with a random password nobody needs. Sign in as **acme-admin** once; from then on you switch people with
**Act as** (`/impersonation`, a reason required), never with a password.

`Access:DevGrants` gives the standing grants listed in `AppHost.cs`:

- acme-admin: everything of these modules, plus "Act as" and `access.grants.manage`;
- the writer: author and publish posts, arrange them in the studio, and `dynamicfields.displays` (Studio's Check asks Seo to
  render the draft, and DynamicFields answers 403 for a draft without it; it also lets them edit displays), and
  `dynamicfields.displays.draft`: whoever arranges a post may save a field's current look as a template (a display
  draft) from the studio's Templates pane («القوالب»);
- the editor: the same, plus review, `content.publish-override` and `content.richtext.full` (to format others' text).

Dev grants are written **lazily**, the first time that person calls the API, so nobody shows in Act as's list until then.
Write them once as acme-admin with `POST /api/identity/grants` (`{userId, permission, scope: "tenant"}`). These grants
stay in the database:

| Who | Permissions | Why |
| --- | --- | --- |
| writer, editor | the permissions above | so Act as lists them before they ever signed in |
| writer | `content.editor` | publishing your own post needs the standing editor right |
| editor | `content.accept`, `content.assign`, `content.editor` | take a submitted post, review it, and publish one you reviewed |
| `content-render` (a client) | `dynamicfields.read`, `keywords.read`, `taxonomies.read` | public renders: Content's own service client reads the post's field, its concepts (keyword links) and its terms |

`content-render` is a service client the playground registers with a new secret on every start. Content uses it to
render pages for anonymous readers. Content's manifest grants those three (ModularBlazor.Module.Content#44); with an
older Content, write the last two by hand as above or keyword links and concepts are missing from public pages.

The link graph tells internal links from external ones by the site's host: set it once in SEO → profile
(`Primary host`: `acme.localhost`). With no profile every link is external and related posts and the orphan report
stay empty.

### Walking the flow

1. As acme-admin:
   - install the starter fields (DynamicFields → catalog);
   - add a press and a category;
   - upload an image to a public folder;
   - save an SEO policy with a rule set to **blocks** (SEO → policy).
2. Act as the writer:
   - write a `post.news` with a long headline;
   - the SEO panel on the post page checks it on open and on every save;
   - "Go to" focuses the value;
   - Validate checks again.
3. Submit it. Act as the editor: accept it, assign it to yourself, approve it.
4. Act as the writer and press **Publish now**. The blocking rule stops it, and the writer gets no way around it.
5. Act as the editor: **Publish anyway** with a reason. The post's history shows *publish checks overridden*, who did it,
   for whom, the reason and the rules it overrode.
6. Open the post in the studio (`/contentdesigner/studio/{id}`). The same panel is docked there, it checks again on save,
   and "Go to" selects the node.
7. Read the page as the public does: `GET /api/content/public/{publicId}/render?device=desktop|mobile|amp&culture=en|ar`.
   It has one h1, srcset and sizes on images, the head tags and JSON-LD.
8. Run `without-seo`: posts publish as before, with no panel and no checks.

Content renders pages for `http://acme.localhost:5085` (`Content:Render:SiteBaseUrl`). AMP is the tenant's setting
(SEO → profile), off at first. The pages are indexable (`Indexing:Indexable`); outside Production the platform marks them
noindex by default.

### Walking phase 2 (SEO rollout wave 8)

Do each step in English and in Arabic (the culture switch, and `culture=ar` on the APIs).

1. **The body.** Upgrade the post kinds to version 2 (DynamicFields → catalog), so a post's blocks sit in one
   `block.body`. Then run Content's body migration: `POST /api/content/body-migration?dryRun=true`, then
   `dryRun=false`, then `POST /api/content/body-migration/revert`. Migrated posts render their body, and
   `body-min-words` counts it.
2. **Displays, not block templates.** The block-template migration's dry run
   (`POST /api/contentdesigner/block-templates/migrate-to-displays`) lists what it would move. In the studio,
   place a block in a view and style it with the canvas toolbar. Properties → Display shows its overrides, which live on
   the page, and **Save to display draft** moves them into the display's draft.
3. **Keyword links.** Give a post concepts (Keywords) and choose the link mode in SEO → policy (tag pages or sameAs). The
   public page links each concept once, to its tag page or to sameAs with `rel="nofollow"`. It never links one inside a
   heading, a link, a quote or a caption.
4. **The link graph.** Publish two posts that link to each other and share concepts.
   `GET /api/seo/related?concept=<id>` lists them, `GET /api/seo/reports/orphans` lists posts no one links to, and each
   answer carries "could link here".
5. **Suggestions.** The SEO panel lists suggested concepts with their reasons, with Add and Dismiss. In Edit values,
   DynamicFields' Keyword picker shows the same suggestions as chips. A new name opens create-concept. **Suggest with
   AI** asks the model on request; it is hidden when the tenant turns Keywords off at `/ai`.
6. **Checks before publishing.** Save a display draft in DynamicFields (do not publish it). The studio's SEO panel checks
   with the drafts (`displays: "draft"`), so the change shows there first, while the public page and the publish gate
   still check what readers get. Delete the draft afterwards.

### Walking phase 3 (the site, SEO rollout wave 11)

Have a few published posts in Arabic and English, a section term on each category, one concept with three or more posts
and one with fewer, and the publication profile's primary host set to `acme.localhost:5085`. Seo's answers are cached
for about a minute. Keep the port: the site makes its own absolute addresses (the `amphtml` link, list pages) from the
primary host, so without it they point at port 80. The [smoke suite](../../e2e) sets it so.

1. **Addresses.** Posts answer at `/{language}/…`. Old addresses (no language) and `?lang=` answer 301.
2. **Lists.** `/ar/`, `/en/{section}` and `/en/tags/{slug}` list posts as cards, page through `?page=`, show
   breadcrumbs and carry JSON-LD. A thin tag is `noindex` and left out of the sitemaps; an empty section is 404.
3. **Crawl files.** `robots.txt` (AI training blocked), `sitemap.xml` and its parts, `sitemap-news.xml`,
   `/.well-known/tdmrep.json`, `feed.xml` and `atom.xml` per page. With `Seo=off`, Site's plain sitemap and robots.
4. **Redirects and links.** A manual redirect (SEO → redirects) and a host other than the primary one answer 301. A
   format of a post (`?format=full-visual`) links keywords to `/{language}/tags/{slug}`.
5. **AMP.** Off: `/amp/…` answers 301, no `amphtml`, no AMP device in the studio or the Displays tab. On: the AMP
   page works.
6. **Indexable off.** Every page is `noindex` with the staging ribbon, and `robots.txt` disallows everything.

## Golden files

`tests/SeoFlow.Golden.Tests` renders every display of DynamicFields.Rendering's starter library. It uses the published
package, the same one Content and Module.Seo pin:

- the post kinds' `full` display as the post's page, and their other displays in a list, as blocks are shown;
- in every device (Default, Desktop, Tablet, Mobile, AMP), in English and Arabic;
- compared by their SEO facts (headings, images, links, head tags, JSON-LD) with `Golden/{field}.{language}.json`. A
  device whose facts equal Default's says so instead of repeating them.

The post kinds' `full-*` formats are rendered as pages too. `ListGoldenTests` renders a section page and a tag page of
every post kind in each list display (`card`, `teaser`, `list-item`) into `Golden/list.{display}.{language}.json`. The
site's own pages (home, section, tag) have their golden files in Module.Site.

`A_post_page_keeps_the_seo_rules` checks every post kind's page in every device and language:

- one h1, first, and heading levels that never skip on the way down;
- width, height, alt and srcset on every image, and sizes on the web;
- title, description, one canonical, and hreflang for ar, en and x-default;
- Open Graph, X and JSON-LD.

The fields are `Fixtures/starter-fields.json`, the starter fields as the DynamicFields API serves them
(`GET /api/dynamicfields/fields/{key}/versions/{latest}`, nulls left out). The post kinds are at version 2, where a
post's blocks sit in one `block.body`, so the samples put a section and every block under the body. Refresh it when the
starter library changes.

```bash
dotnet test samples/SeoFlow/tests/SeoFlow.Golden.Tests
UPDATE_GOLDEN=1 dotnet test samples/SeoFlow/tests/SeoFlow.Golden.Tests   # rewrite the files, then review the diff
```

When you bump `DynamicFieldsRenderingVersion`, run with `UPDATE_GOLDEN=1` and read the diff: each change in a golden
file is a change in what search engines see.
