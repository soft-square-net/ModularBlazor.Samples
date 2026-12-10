# ModularBlazor.Samples

Small demo modules for the [ModularBlazor](https://github.com/soft-square-net/ModularBlazor.Platform) platform. Each one shows one way to build a module and is
released as its own bundle; they share a repo because they are examples, not products.

> **Status: moved in.** Every sample moved here from the platform repo and builds against the platform packages.

| Sample | Shows | Folder |
| --- | --- | --- |
| Greeting | the smallest host module (one project, `IRuntimeModule` + endpoints) and its API client | [`samples/Greeting`](samples/Greeting) |
| Inventory | a layered module (Domain, Application, Infrastructure) storing data in each tenant's own database, and its API client | [`samples/Inventory`](samples/Inventory) |
| Pulse | a host module with a background service and its own ASP.NET Core pipeline | [`samples/Pulse`](samples/Pulse) |
| Leave | a workflow provider: gives the workflow engine events, actions and a default workflow for the domain `hr`, with the platform's contract test kit | [`samples/Leave`](samples/Leave) |
| SeoFlow | not a module: a playground running Content, DynamicFields, ContentDesigner, Module.Seo, Storage and Impersonation together, and golden files for the starter displays | [`samples/SeoFlow`](samples/SeoFlow) |
| Dashboard | a client-only module (a .dll), lazy loaded | [`samples/Dashboard`](samples/Dashboard) |
| Reports | a client-only module shipped as a .nupkg | [`samples/Reports`](samples/Reports) |
| NewsArticlePack | not a module: a configuration pack (fields, a display, templates) for a news article kind | [`samples/NewsArticlePack`](samples/NewsArticlePack) |
| Arabic newsroom demo | not a module: a complete Arabic customer demo of the platform (18 modules, a cast of 13 people, seeded Arabic stories, a scene script, a screen recorder and a Playwright runner); `demo.ps1 start` | [`demo/arabic-newsroom`](demo/arabic-newsroom) |

Dashboard and Reports used to be seeded by the platform as core client modules; here they are ordinary installable
samples: upload the .dll (Dashboard) or the .nupkg from `dotnet pack` (Reports) in the admin area.

## Layout

```
samples/<Name>/   one folder per sample, each with its own src/, playground/ and module.json
demo/             runnable customer demos (not modules)
e2e/              the newsroom smoke suite (Playwright) on the SeoFlow playground, nightly and on demand
```

## The end-to-end smoke suite

[`e2e/`](e2e) walks the newsroom flow in a browser on the SeoFlow playground: a post kind in DynamicFields, a post in
Content, its design in ContentDesigner, and the public page in English and Arabic, checked for its head, JSON-LD, AMP
validity and accessibility. It runs every night and on demand, not on pull requests; [e2e/README.md](e2e/README.md)
says how to run it yourself.

## How it builds and ships

- It compiles against the platform's contract packages (`WebApi.Contracts`, `ModularBlazor.Abstractions`, ...) from the
  soft-square-net GitHub Packages feed. It never references platform source.
- CI packs one bundle per release: `<module>-<version>.modpkg`, a zip with `module.json`, `server/`, `client/` and
  `contracts/`. The platform's admin area installs it: server part first (tenant migrations), then the client part.
- One version for the whole bundle, set once from the git tag. Unchanged parts are skipped on install.
- An API client ships once, inside the bundle that owns the API, as a hidden client module. Modules that call it
  reference its package with `ExcludeAssets="runtime"` and declare a dependency with a version range in `module.json`.

## Building

```bash
dotnet build ModularBlazor.Samples.slnx
```

The platform packages come from the soft-square-net GitHub Packages feed, which needs a token to restore even though
the packages are public: create a personal access token (classic) with `read:packages` and put it in the environment
as `GITHUB_PACKAGES_TOKEN` (`NuGet.Config` reads it). The platform version is pinned once, in `global.json`.

To try a sample, zip its server project's build output (`bin/Debug/net10.0`) and upload it in the platform's admin
area. The bundle packaging described below comes later.

## Developing

`playground/` will hold a small Aspire AppHost: the platform's containers (gateway, WebApi, identity, Blazor client)
plus this repo's projects, loaded from their build output, so F5 shows a change without packing or uploading.

## Branches

Trunk-based: `main` always produces an installable bundle; short-lived `feat/...` and `fix/...` branches; a release
is a tag such as `v1.2.0`.
