# ArchivingCentral: the central archive, end to end

Two publications (`daily`, `weekly`) and the central archive tenant (`archive`) on one host, with the modules
Organization, Storage and Archiving, and a MinIO bucket as the archive's store. Use it to walk the whole flow in the
browser: deposit from one publication, see the file from the other, ask for access, set quotas, withdraw, search, connect a
bucket. It is not a module, and nothing here ships.

```
postgres ─► identity (6090)
         └► webapi (6080) ◄── client front (6070) ──► blzwebclient (6071)
minio (S3 6900, console 6901)
```

It uses **its own ports** (6070, 6071, 6080, 6090, 6900, 6901 and the dashboard on 16270), so it runs next to the lab and
the other playgrounds (5070-5095). The Blazor client reads its identity and gateway addresses from
`wwwroot/appsettings.json`; a small front on 6070 ([`ClientFront.cs`](playground/ClientFront.cs)) answers that file with
the new ports and forwards the rest, so no file of the platform checkout changes.

## Run it

The workspace is the same as the other playgrounds' (`<workspace>/Platform`, `Module.Organization`, `Module.Storage`,
`Module.Archiving`, built in Debug; see [../SeoFlow/README.md](../SeoFlow/README.md)).

```bash
cd samples/ArchivingCentral/playground
dotnet run --launch-profile dev -p:Workspace=D:/src/modularblazor/
# another Archiving checkout, for example a fix branch:
Playground__Archiving=D:/src/Archiving-fix dotnet run --launch-profile dev
```

Then, once, in PowerShell (it is idempotent):

```powershell
./setup.ps1 -PlatformRoot D:/src/modularblazor/Platform
```

`setup.ps1` does what the product's own screens do, through the same API:

1. the org `central-news`: the sector **Central Services** with the department **Central Archive** (owns the tenant
   `archive`), and a sector for each publication (own `daily` and `weekly`);
2. the three tenant seeds for deployment `central`, and waits for the host to provision them;
3. a tenant link from each publication to the Central Archive, with `archive.deposit` and `archive.read`, accepted
   (default visibility `publications`; a 50 MB collection quota for `daily`);
4. the bucket, the way the bucket wizard does it: tests the connection to MinIO, creates the bucket `archive-central`,
   tests it with a probe object, attaches it as the archive's Hot placement.

What the AppHost wires (everything the host, not the data, decides):

| Setting | Value |
| --- | --- |
| `Archiving:CentralTenant` | `archive`: that tenant answers the central routes, the others are publications (one host, one setting set) |
| `Archiving:ApiBaseUrl` | the gateway, `http://localhost:6080` |
| `Archiving:DeploymentId` | `central`: a link names seeds, an agreement tenants, so the archive asks Organization which tenant each seed made (its service client is also one of `Organization:ServiceClients`). Needs the Archiving fix of [Module.Archiving#11](https://github.com/soft-square-net/ModularBlazor.Module.Archiving/pull/11) |
| `Archiving:ServiceClientId` / `ServiceClientSecret` | the module's service client `archiving-service`; a new secret on every start |
| `Tenancy:CrossTenant:Grants` | each publication may call `archive.deposit` and `archive.read` of `archive` |
| `DataProtection:KeysPath` | one persisted key ring for the host: Storage keeps connection secrets with it, and export tickets must open in the archive tenant |
| `Organization:*` | Central mode with its connector pointed at itself; `Platform:DeploymentId=central` |

## Accounts (development only)

Sign in at <http://localhost:6070>; the language switch is in the header (Arabic is the default).

| Account | Tenant | Password | Rights |
| --- | --- | --- | --- |
| `admin@modular.local` | none (platform admin) | from the platform's identity `appsettings.Development.json` | the org, seeds and links |
| `daily-admin@modular.local` | `daily` | `Dev-Daily-Admin-2026!` | `archiving.*`, `storage.*` |
| `daily-writer@modular.local` | `daily` | `Dev-Daily-Writer-2026!` | view and deposit |
| `weekly-admin@modular.local` | `weekly` | `Dev-Weekly-Admin-2026!` | `archiving.*`, `storage.*` |
| `weekly-writer@modular.local` | `weekly` | `Dev-Weekly-Writer-2026!` | view and deposit |
| `archive-admin@modular.local` | `archive` | `Dev-Archive-Admin-2026!` | the central archive's staff |

MinIO: user `playground`, password `playground-minio-secret`, console <http://localhost:6901>. These are the playground's
values; a real deployment keeps its keys in a secret store, and the docs only ever show placeholders.

## Known limits

- Background rule deposits wait in the queue until someone presses **Send now**: tenant-bound service tokens do not
  exist yet (Archiving README).
- The Explorer has no second "Central archive" place yet, and offers no "Deposit to central archive" entry: deposits go through the
  API (`POST /api/archiving/connector/deposits`, then `.../deposits/send`), and a publication browses the archive through
  `GET /api/archiving/connector/archive/catalog`.
- Opening a file in the Explorer follows a signed link on the API host, which carries no tenant here (500): use tenant host names or download.
- MinIO has no public-access-block API: the bucket wizard reports that step as failed after making the bucket.
- A deposit's visibility `publications` shows the file only to the tenants it names (`allowedTenants`); `organization` shows it to every linked publication.

Data stays in the Docker volumes `archiving-central-data` and `archiving-central-minio` and in `playground/.data`;
`Playground:Volume` and `Playground:MinioVolume` name others. Stop with Ctrl+C; the volumes are never removed for you.
