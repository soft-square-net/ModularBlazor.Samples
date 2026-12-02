# SeoFlow: the SEO flow, end to end

The modules of the SEO flow working together: Content's posts and publish gate, DynamicFields' post kinds and displays,
the ContentDesigner studio, Module.Seo's policy, checks and panel, Storage's images, and Impersonation's "Act as".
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
  Module.Storage/            ModularBlazor.Module.Storage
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

It uses the fixed ports of every module playground (identity 5090, WebApi 5080, Blazor client 5070), so stop other
playgrounds first, and stop this one when you are done. Data stays in the Docker volume `seoflow-playground-data` and
in `playground/.data` (module catalogs and Storage's blobs).

### People and grants

The identity service seeds `admin@`, `acme-admin@` and `editor@` (Erin Editor). The playground adds `writer@` (Wafa
Writer) with a random password nobody needs. Sign in as **acme-admin** once; from then on you switch people with
**Act as** (`/impersonation`, a reason required), never with a password.

`Access:DevGrants` gives the standing grants listed in `AppHost.cs`:

- acme-admin: everything of these modules, plus "Act as" and `access.grants.manage`;
- the writer: author and publish posts, arrange them in the studio;
- the editor: the same, plus review and `content.publish-override`.

Dev grants are written **lazily**, the first time that person calls the API, so nobody shows in Act as's list until then.
Write them once as acme-admin with `POST /api/identity/grants` (`{userId, permission, scope: "tenant"}`). These grants
stay in the database:

| Who | Permissions | Why |
| --- | --- | --- |
| writer, editor | the permissions above | so Act as lists them before they ever signed in |
| writer | `content.editor` | publishing your own post needs the standing editor right |
| editor | `content.accept`, `content.assign`, `content.editor` | take a submitted post, review it, and publish one you reviewed |
| `content-render` (a client) | `dynamicfields.read` | public renders: Content's own service client reads the post's field |

`content-render` is a service client the playground registers with a new secret on every start. Content uses it to
render pages for anonymous readers.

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

Content renders pages for `https://news.example.test` (`Content:Render:SiteBaseUrl`) with AMP on for acme. The pages are
indexable (`Indexing:Indexable`); outside Production the platform marks them noindex by default.

## Golden files

`tests/SeoFlow.Golden.Tests` renders every display of DynamicFields.Rendering's starter library. It uses the published
package, the same one Content and Module.Seo pin:

- the post kinds' `full` display as the post's page, and their other displays in a list, as blocks are shown;
- in every device (Default, Desktop, Tablet, Mobile, AMP), in English and Arabic;
- compared by their SEO facts (headings, images, links, head tags, JSON-LD) with `Golden/{field}.{language}.json`. A
  device whose facts equal Default's says so instead of repeating them.

`A_post_page_keeps_the_seo_rules` checks every post kind's page in every device and language:

- one h1, first, and heading levels that never skip on the way down;
- width, height, alt and srcset on every image, and sizes on the web;
- title, description, one canonical, and hreflang for ar, en and x-default;
- Open Graph, X and JSON-LD.

The fields are `Fixtures/starter-fields.json`, the starter fields as the DynamicFields API serves them
(`GET /api/dynamicfields/fields/{key}/versions/1`). Refresh it when the starter library changes.

```bash
dotnet test samples/SeoFlow/tests/SeoFlow.Golden.Tests
UPDATE_GOLDEN=1 dotnet test samples/SeoFlow/tests/SeoFlow.Golden.Tests   # rewrite the files, then review the diff
```

When you bump `DynamicFieldsRenderingVersion`, run with `UPDATE_GOLDEN=1` and read the diff: each change in a golden
file is a change in what search engines see.
