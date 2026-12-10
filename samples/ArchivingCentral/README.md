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
| `Identity:ServiceClients:0:BoundTenants` | `daily`, `weekly`: the Archiving service client may ask the identity service for a token **bound to** one of them (`tenant=daily` on the client-credentials request), never to `archive` or `*`. The background deposits use it (Platform preview.34). No `Archiving:DeploymentId`: Organization's links carry the tenant ids (Organization preview.3), and the seed lookup is only the fallback for older links |
| `Archiving:ServiceClientId` / `ServiceClientSecret` | the module's service client `archiving-service`; a new secret on every start |
| `Tenancy:CrossTenant:Grants` | each publication may call `archive.deposit` and `archive.read` of `archive` (a bound token is admitted on the archive's cross-tenant routes only through these) |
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

- Background deposits need the service client to read the publication's files: the narrow Storage right `storage.archive-read` (one file by id: properties, link, export ticket; no listing, writing or deleting) does it. The Archiving module writes it with the service client's other grants in each tenant (`setup.ps1` checks it, and grants it only if an older Archiving did not); the publications never get `storage.admin`. `storage.lifecycle` alone does not cover reading a file; without the right a folder rule queues nothing and logs "the service client could not read file ... needs the Storage right storage.archive-read". In the `archive` tenant the client holds `storage.archive-write` (granted by `setup.ps1`, which also takes away a `storage.admin` an earlier run gave): the collections, their quota, imports into them, restores and purging of their files, inside collections only (not listing, reading content, sharing or settings; the Storage README lists the routes). The Archiving module's manifest cannot ask for it (its rights go to every tenant), so the script grants it in the archive tenant only. Nothing in the playground holds `storage.admin` for the service client any more. Needs Storage with the right and Archiving (see the PRs).
- A rule deposit fires on a **new version** of a file in the rule's folder (`storage.file-versioned.v1`): the first upload of a file does not, upload the same name again with Replace. The deposit is sent within a second by the event, and the sync worker (`Archiving:SyncMinutes`, 5) sends what waits and finishes imports; a file in the central place shows after its import ends.
- A deposit's default visibility follows its licence (none: `owner`, which only the depositor sees) and the agreement can only narrow it; `publications` needs `allowedTenants`, and closed originals show a lock (Request access).
- MinIO has no public-access-block API: the bucket wizard reports that step as failed after making the bucket.
- A deposit's visibility `publications` shows the file only to the tenants it names (`allowedTenants`); `organization` shows it to every linked publication (while the agreement's default is `publications`, which narrows it).

Data stays in the Docker volumes `archiving-central-data` and `archiving-central-minio` and in `playground/.data`;
`Playground:Volume` and `Playground:MinioVolume` name others. Stop with Ctrl+C; the volumes are never removed for you.
