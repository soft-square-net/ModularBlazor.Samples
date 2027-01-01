# Arabic customer demo (Al-Fajr newsroom)

A one-command, Arabic-first demo of the whole platform: the fictional **Al-Fajr** newsroom and its sport title, 13 people with
Arabic names, right-to-left screens, Arabic stories, and a scripted walkthrough of 19 scenes. It is built from the NewsRoom
walkthrough demo (`Module.NewsRoom/script/demo`) and the "complete demo" host, widened to every module.

This copy is the **second demo** (`arabicdemo2`): built from current `main` with every published module, and kept apart from
the first one so that both can exist. Its data is in the Docker volumes `arabicdemo2-data` and `arabicdemo2-opensearch`,
its deployment id is `arabicdemo2`, and its ports are 5270 (app), 5280 (gateway, console, public site), 5290 (identity),
5325/5326 (Mailpit) and 5740 (Readers). Against the first copy it adds the Ads Server, GeoIP (no database: addresses are
unknown) and the Audience admin pages, turns the new Content Designer studio on for the tenant, and saves every public
story's layout as a template with an Arabic name. The module list is in `modules.ps1`. The generated docs tools under
`tools/` still describe the first copy's ports.

**Secondary storage.** MinIO (`minio/minio` RELEASE.2023-03-13T19-46-17Z, S3 API on 5300, console on 5301, volume
`arabicdemo2-minio`) is configured as the Storage connection `minio`, with a bucket `arabicdemo2`. New files still go to
the local disk until a platform admin places the tenant, or a tier, on `minio` (Storage connections page). The access
key pair is `minioAccessKey` / `minioSecretKey` in `.data\secrets.json`. The bucket allows anonymous downloads, and this
MinIO release has known security fixes missing: keep it on your own machine.

**Development use only.** Accounts and passwords are made on your machine at the first start.

```powershell
powershell -ExecutionPolicy Bypass -File .\demo.ps1 start -ReposRoot <folder with Platform, Readers and Module.*>
powershell -ExecutionPolicy Bypass -File .\demo.ps1 console      # scenes, cast and the screen recorder
```

| File | What it is |
| --- | --- |
| `demo.ps1` | start / stop / reset / shift / simple-editor / unlock / console |
| `AppHost.cs`, `arabicdemo2.csproj` | the Aspire host: identity, core, gateway, client, Elsa Studio, Readers, OpenSearch, Mailpit; the Arabic cast and grants |
| `install.ps1` | installs every module through the host's admin API, like a deployment |
| `seed.ps1`, `seed-extras.ps1`, `seed-files.ps1`, `stories.json`, `keywords.json` | the Arabic data |
| `brand/alfajr/` | the look of the public site: logo, icon, `brand.css`, and its fonts Noto Kufi Arabic and IBM Plex Sans Arabic (SIL Open Font License, texts beside them). Needs a Module.Site with `Site:BrandFolder` |
| `simple-editor.ps1`, `simple-editor.json`, `simple-editor-guide.md` | `demo.ps1 simple-editor`: a writer (Salma Fouad) with *My desk* as the home page, four posts (a draft, one sent back, one in review, one published), two tasks with a deadline and Arabic names for two kinds; safe to run again. The guide is one page, in Arabic, for such a writer |
| `seed-tournament.ps1` | Palms Cup: four invented teams with rosters and squads, a league, and its first match played (2-1) with line-ups, a substitution, goals and a card (run by `seed-extras.ps1`; safe to run again) |
| `cast.json`, `scenes.json` (`scenes-src.py`) | the cast and the ordered scenes; the console and the docs are made from them |
| `console/` | the demo console served at `/demo/index.html`: scenes, cast, links, and a screen recorder (MediaRecorder, saves `.webm`) with a floating window |
| `walkthrough/` | a Playwright script that plays the scenes with Arabic captions, screenshots and optional video |
| `tools/gen-docs.py` | writes the docs section "Demo" (Arabic and English) from `scenes.json` and `cast.json` |

Full documentation: the **Demo** section of the docs site (run, cast, one chapter per module, the full script, recording,
troubleshooting).

**Central Archive.** The tenant `archive` is the shared archive of the organization (unit *Central Services > Central
Archive*); alfajr is linked to it (`archive.deposit`, `archive.read`, 1 GB collection quota). `central-archive.ps1` makes
the tenant, the link and the service client's grants on every start (only what is missing); the host settings are in
`AppHost.cs`. Its administrator is `archive-admin@modular.local` (organisation `archive`, the demo password). In alfajr,
deposit from the Files explorer or a post, and see the Archiving pages. The archive's files stay on the local disk.

## Content Designer design v1

The new Designer and Writer screens are in Content Designer PRs #130 to #132, still drafts. To show them, check out `origin/claude/studio-v2-send`
in `Module.ContentDesigner` before the first `start`. On a demo that is already seeded the client part must be uploaded again with `replace = true`,
because its version did not change.
