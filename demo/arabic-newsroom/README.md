# Arabic customer demo (Al-Fajr newsroom)

A one-command, Arabic-first demo of the whole platform: the fictional **Al-Fajr** newsroom and its sport title, 13 people with
Arabic names, right-to-left screens, Arabic stories, and a scripted walkthrough of 19 scenes. It is built from the NewsRoom
walkthrough demo (`Module.NewsRoom/script/demo`) and the "complete demo" host, widened to every module.

**Development use only.** Accounts and passwords are made on your machine at the first start.

```powershell
powershell -ExecutionPolicy Bypass -File .\demo.ps1 start -ReposRoot <folder with Platform, Readers and Module.*>
powershell -ExecutionPolicy Bypass -File .\demo.ps1 console      # scenes, cast and the screen recorder
```

| File | What it is |
| --- | --- |
| `demo.ps1` | start / stop / reset / shift / unlock / console |
| `AppHost.cs`, `arabicdemo.csproj` | the Aspire host: identity, core, gateway, client, Elsa Studio, Readers, OpenSearch, Mailpit; the Arabic cast and grants |
| `install.ps1` | installs every module through the host's admin API, like a deployment |
| `seed.ps1`, `seed-extras.ps1`, `seed-files.ps1`, `stories.json`, `keywords.json` | the Arabic data |
| `cast.json`, `scenes.json` (`scenes-src.py`) | the cast and the ordered scenes; the console and the docs are made from them |
| `console/` | the demo console served at `/demo/index.html`: scenes, cast, links, and a screen recorder (MediaRecorder, saves `.webm`) with a floating window |
| `walkthrough/` | a Playwright script that plays the scenes with Arabic captions, screenshots and optional video |
| `tools/gen-docs.py` | writes the docs section "Demo" (Arabic and English) from `scenes.json` and `cast.json` |

Full documentation: the **Demo** section of the docs site (run, cast, one chapter per module, the full script, recording,
troubleshooting).
