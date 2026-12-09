// Central archive playground: two publications and the central archive tenant on one host, for walking the Archiving
// Central Department end to end in the browser (README.md).
//
//   Organization  the central service and its own connector (one deployment, "central"): its seeds create the tenants
//   Storage       files, the Explorer, and the tenant-owned bucket connections (MinIO here, never a real cloud)
//   Archiving     the publications' connector side and the archive tenant's central side (Archiving:CentralTenant)
//
//   postgres ─► identity (6090)    tenant store + tenant databases + identity database
//            └► webapi (6080)  ◄── client front (6070) ──► blzwebclient (6071)
//   minio (6900, console 6901)
//
// Tenants (created by setup.ps1 from Organization seeds): daily and weekly, the two publications; archive, owned by the
// department "Central Archive" of the sector "Central Services".
//
// Fresh ports, on purpose: the lab and the other playgrounds use 5070-5095 (the client reads its identity and gateway
// addresses from wwwroot/appsettings.json, which the client front rewrites; see ClientFront.cs). Data stays in the Docker
// volumes "archiving-central-data" and "archiving-central-minio" and in playground/.data.
//
// Every secret here is a DEVELOPMENT value of this playground. Real deployments keep them in a secret store.

using System.Reflection;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

const int IdentityPort = 6090;
const int WebApiPort = 6080;
const int ClientPort = 6070;
const int ClientDevPort = 6071;
const int MinioPort = 6900;
const int MinioConsolePort = 6901;
const string Issuer = "http://localhost:6090/";
const string ClientOrigin = "http://localhost:6070";
const string Gateway = "http://localhost:6080";
const string Archive = "archive";
string[] publications = ["daily", "weekly"];

var volume = builder.Configuration["Playground:Volume"] is { Length: > 0 } v ? v : "archiving-central-data";
var minioVolume = builder.Configuration["Playground:MinioVolume"] is { Length: > 0 } mv ? mv : "archiving-central-minio";

// Development credentials of the playground's MinIO (the S3 stand-in): written in the README on purpose.
const string MinioUser = "playground";
const string MinioPassword = "playground-minio-secret";

// Service clients: Organization's connector (client credentials), and Archiving's own (storage.lifecycle in the archive
// tenant, granted by setup.ps1). New secrets on every start; the identity service updates the clients.
const string ConnectorClientId = "organization-connector";
var connectorSecret = "Dev-" + Guid.NewGuid().ToString("N");
const string ArchivingClientId = "archiving-service";
var archivingSecret = "Dev-" + Guid.NewGuid().ToString("N");

// Fixed container names: cleanups of the other playgrounds' containers (tenant-data-*, minio-*) leave these alone.
var tenantData = builder.AddPostgres("tenant-data").WithContainerName("archiving-central-pg").WithDataVolume(volume);
var tenantStore = tenantData.AddDatabase("TenantStore", databaseName: "PlaygroundTenants");
var identityDb = tenantData.AddDatabase("identity-db", databaseName: "identity");

builder.AddContainer("minio", "minio/minio", "RELEASE.2025-09-07T16-13-09Z")
    .WithContainerName("archiving-central-minio")
    .WithArgs("server", "/data", "--console-address", ":9001")
    .WithEnvironment("MINIO_ROOT_USER", MinioUser)
    .WithEnvironment("MINIO_ROOT_PASSWORD", MinioPassword)
    .WithVolume(minioVolume, "/data")
    .WithEndpoint(port: MinioPort, targetPort: 9000, scheme: "http", name: "s3", isExternal: true)
    .WithEndpoint(port: MinioConsolePort, targetPort: 9001, scheme: "http", name: "console", isExternal: true);

// Dev accounts: one admin and one writer for each publication, and the archive's admin. Their passwords are the
// playground's, in the README. Password of the platform admin (admin@modular.local): the identity service's Development
// settings.
var people = new (string Email, string Name, string Tenant, string Password)[]
{
    ("daily-admin@modular.local", "Dina Daily", "daily", "Dev-Daily-Admin-2026!"),
    ("daily-writer@modular.local", "Wael Daily", "daily", "Dev-Daily-Writer-2026!"),
    ("weekly-admin@modular.local", "Widad Weekly", "weekly", "Dev-Weekly-Admin-2026!"),
    ("weekly-writer@modular.local", "Walid Weekly", "weekly", "Dev-Weekly-Writer-2026!"),
    ("archive-admin@modular.local", "Amal Archive", "archive", "Dev-Archive-Admin-2026!"),
};

var identity = builder.AddProject<Projects.WebApi_Identity_Server>("identity", launchProfileName: null)
    .WithHttpEndpoint(port: IdentityPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("Identity__Issuer", Issuer)
    // The client's address is the front's port: its redirect URIs and the CORS origins follow.
    .WithEnvironment("Identity__BlazorClient__RedirectUris__0", ClientOrigin + "/authentication/login-callback")
    .WithEnvironment("Identity__BlazorClient__PostLogoutRedirectUris__0", ClientOrigin + "/authentication/logout-callback")
    .WithEnvironment("Cors__AllowedOrigins__0", Gateway)
    .WithEnvironment("Cors__AllowedOrigins__1", ClientOrigin)
    // The connector's client takes the identity service's one configurable slot (as Module.Organization's playground does).
    .WithEnvironment("Identity__ElsaClient__ClientId", ConnectorClientId)
    .WithEnvironment("Identity__ElsaClient__ClientSecret", connectorSecret)
    .WithEnvironment("Identity__ServiceClients__0__ClientId", ArchivingClientId)
    .WithEnvironment("Identity__ServiceClients__0__ClientSecret", archivingSecret)
    .WithEnvironment("Identity__ServiceClients__0__DisplayName", "Archiving service")
    .WithReference(identityDb, connectionName: "identity").WaitFor(identityDb)
    .WithHttpHealthCheck("/health");
// Tenant-bound service tokens (Platform preview.34): the client may ask a token that says "I come from daily" or "from weekly" (the
// tenant parameter of its client-credentials request), never one for the archive or any other tenant. The background deposits use them.
for (var i = 0; i < publications.Length; i++)
    identity.WithEnvironment($"Identity__ServiceClients__0__BoundTenants__{i}", publications[i]);
string[] tenantIds = [.. publications, Archive];
for (var i = 0; i < tenantIds.Length; i++)
{
    identity.WithEnvironment($"Identity__Seed__Tenants__{2 + i}__Id", tenantIds[i])
        .WithEnvironment($"Identity__Seed__Tenants__{2 + i}__DisplayName", char.ToUpper(tenantIds[i][0]) + tenantIds[i][1..]);
}
for (var i = 0; i < people.Length; i++)
{
    var (email, name, tenant, password) = people[i];
    var u = 3 + i;
    identity.WithEnvironment($"Identity__Seed__Users__{u}__Email", email)
        .WithEnvironment($"Identity__Seed__Users__{u}__Password", password)
        .WithEnvironment($"Identity__Seed__Users__{u}__DisplayName", name)
        .WithEnvironment($"Identity__Seed__Users__{u}__Memberships__0__Tenant", tenant)
        .WithEnvironment($"Identity__Seed__Users__{u}__Memberships__0__Role", "member");
}

var data = Metadata("PlaygroundData");
const string ClientLocal = "Modules__Settings__client-modules__ClientModules__Local__";
const string Org = "Modules__Settings__organization__Organization__";
const string Arch = "Modules__Settings__archiving__Archiving__";
var webApi = builder.AddProject<Projects.WebApi>("webapi", launchProfileName: null)
    .WithHttpEndpoint(port: WebApiPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("Modules__Pool", "playground")
    .WithEnvironment("Modules__Role", "Api")
    .WithEnvironment("Modules__Path", Path.Combine(data, "modules"))
    .WithEnvironment("Modules__Settings__client-modules__ClientModules__Path", Path.Combine(data, "client-modules"))
    .WithReference(tenantStore).WaitFor(tenantStore)
    .WithEnvironment("DatabaseServers__TenantStore__Provider", "PostgreSql")
    .WithReference(tenantData)
    .WithEnvironment("DatabaseServers__tenant-data__Provider", "PostgreSql")
    .WithEnvironment("Auth__Authority", Issuer)
    .WithEnvironment("Auth__Audience", "modular-webapi")
    .WithEnvironment("Auth__Members__ClientSecret", IdentityDevSetting("Identity:MembersClient:ClientSecret"))
    .WithEnvironment("Cors__AllowedOrigins__0", ClientOrigin)
    // One key ring for every tenant of the host: Storage keeps its connections' secrets with it, and the publications'
    // export tickets must open in the archive tenant (Archiving's README).
    .WithEnvironment("DataProtection__KeysPath", Path.Combine(data, "dp-keys"))
    .WithEnvironment("Modules__Settings__storage__Storage__Local__Root", Path.Combine(data, "blobs"))
    // The host's seed reconciler serves this deployment's seeds: short intervals for the playground.
    .WithEnvironment("Platform__DeploymentId", "central")
    .WithEnvironment("Tenancy__Seeds__Interval", "00:00:15")
    // Organization: the central service, and its connector pointed at itself.
    .WithEnvironment(Org + "Mode", "Central")
    .WithEnvironment(Org + "TrustedIssuers", Issuer)
    .WithEnvironment(Org + "ServiceClients", ConnectorClientId + "," + ArchivingClientId)
    .WithEnvironment(Org + "CentralUrl", Gateway + "/api/organization/")
    .WithEnvironment(Org + "TokenEndpoint", Issuer + "connect/token")
    .WithEnvironment(Org + "ClientId", ConnectorClientId)
    .WithEnvironment(Org + "ClientScope", "api")
    .WithEnvironment(Org + "ClientSecret", connectorSecret)
    .WithEnvironment(Org + "PollInterval", "00:00:05")
    // Archiving: the tenant "archive" is the central archive, the others deposit to it (one host, one setting set).
    .WithEnvironment(Arch + "CentralTenant", Archive)
    // No Archiving:DeploymentId: the links carry the tenant ids (Organization 1.0.0-preview.3), and the seed lookup is only the fallback for older links.
    .WithEnvironment(Arch + "ApiBaseUrl", Gateway)
    .WithEnvironment(Arch + "ServiceAuthority", Issuer)
    .WithEnvironment(Arch + "ServiceClientId", ArchivingClientId)
    .WithEnvironment(Arch + "ServiceClientSecret", archivingSecret)
    .WithEnvironment(Arch + "AgreementCacheSeconds", "5")
    .WaitFor(identity)
    .WithHttpHealthCheck("/health");

// The calls between tenants the host allows (empty by default): each publication deposits to and reads from the archive.
var grant = 0;
foreach (var publication in publications)
    foreach (var capability in (string[])["archive.deposit", "archive.read"])
    {
        webApi.WithEnvironment($"Tenancy__CrossTenant__Grants__{grant}__Caller", publication)
            .WithEnvironment($"Tenancy__CrossTenant__Grants__{grant}__Server", Archive)
            .WithEnvironment($"Tenancy__CrossTenant__Grants__{grant}__Capability", capability);
        grant++;
    }

// Development only (Access:DevGrants): standing grants written the first time each account calls the API in its tenant.
var devGrants = new List<(string Tenant, string Email, string[] Permissions)>();
foreach (var (email, _, tenant, _) in people)
{
    var admin = email.Contains("-admin@");
    string[] permissions = (tenant, admin) switch
    {
        (Archive, _) => ["archiving.*", "storage.*", "access.grants.manage", "users.email.read"],
        (_, true) => ["archiving.*", "storage.*", "access.grants.manage", "users.email.read"],
        _ => ["archiving.view", "archiving.deposit", "storage.access"],
    };
    devGrants.Add((tenant, email, permissions));
}
for (var g = 0; g < devGrants.Count; g++)
{
    webApi.WithEnvironment($"Access__DevGrants__{g}__Tenant", devGrants[g].Tenant)
        .WithEnvironment($"Access__DevGrants__{g}__Email", devGrants[g].Email);
    for (var i = 0; i < devGrants[g].Permissions.Length; i++)
        webApi.WithEnvironment($"Access__DevGrants__{g}__Permissions__{i}", devGrants[g].Permissions[i]);
}

// The modules, in the order they are installed (the API clients before the UIs that use them).
var modules = new (string Name, string Id, string[] ClientParts)[]
{
    ("Organization", "organization", ["WebApi.Modules.Organization.Client", "Module.Organization"]),
    ("Storage", "storage", ["WebApi.Modules.Storage.Client", "Module.Storage", "Module.Storage.Shares"]),
    ("Archiving", "archiving", ["WebApi.Modules.Archiving.Client", "Module.Archiving"]),
};
foreach (var (name, id, clientParts) in modules)
{
    var root = Path.GetFullPath(builder.Configuration[$"Playground:{name}"] ?? Path.Combine(Metadata("Workspace"), $"Module.{name}"));
    var web = Path.Combine(root, "src", $"WebApi.Modules.{name}.Web", "bin", "Debug", "net10.0");
    var parts = clientParts.Select(p => (Part: p.Split('/')[0], Path: ClientPart(root, p))).ToArray();
    var missing = parts.Where(p => !Path.Exists(p.Path)).Select(p => p.Path).ToList();
    if (!File.Exists(Path.Combine(web, $"soft.square.net.WebApi.Modules.{name}.Web.dll"))) missing.Insert(0, web);
    if (missing.Count > 0)
        throw new InvalidOperationException(
            $"{name}: no Debug build in {root} (missing {string.Join(", ", missing)}). Build the checkout (README.md), or name another one with Playground:{name}.");
    Console.WriteLine($"{name}: loading the module built in {root}.");
    webApi.WithEnvironment($"Modules__Local__{id}", web + Path.DirectorySeparatorChar);
    foreach (var (part, path) in parts) webApi.WithEnvironment(ClientLocal + part, path);
}

builder.AddProject<Projects.ModularBlazor_BlzWebClient>("blzwebclient", launchProfileName: null)
    .WithHttpEndpoint(port: ClientDevPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WaitFor(identity)
    .WaitFor(webApi);
ClientFront.Start(ClientPort, ClientDevPort, IdentityPort, WebApiPort);

Console.WriteLine($"Open {ClientOrigin}. Next: setup.ps1 creates the org, the three tenants, the links and the bucket (README.md).");
builder.Build().Run();

static string ClientPart(string root, string part)
{
    var project = part.Split('/')[0];
    var bin = Path.Combine(root, "src", project, "bin", "Debug", "net10.0");
    if (!part.Contains('/')) return Path.Combine(bin, $"soft.square.net.{project}.dll");
    var sub = part[(project.Length + 1)..].TrimEnd('/');
    return (sub.Length == 0 ? bin : Path.Combine(bin, sub)) + Path.DirectorySeparatorChar;
}

// A value of the identity service's appsettings.Development.json, in the platform checkout ("" when it has none).
static string IdentityDevSetting(string key)
{
    var file = Path.Combine(Path.GetDirectoryName(new Projects.WebApi_Identity_Server().ProjectPath)!, "appsettings.Development.json");
    if (!File.Exists(file)) return "";
    return new ConfigurationBuilder().AddJsonFile(file).Build()[key] ?? "";
}

static string Metadata(string key) =>
    Assembly.GetEntryAssembly()!.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value!;
