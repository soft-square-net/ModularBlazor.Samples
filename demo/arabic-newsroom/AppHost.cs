// Arabic customer demo app host (DEVELOPMENT ONLY, local machine). Every module, starting EMPTY:
//  - no seeded tenants (the Tenancy core module's alfajr/globex seed is switched off below),
//  - no seeded people except the bootstrap platform admin (identity dev config, edited in this demo's Platform copy),
//  - no development grants (tenant rights are granted from the UI, or with grant.ps1 where the UI has no page).
// Based on Module.NewsRoom/script/demo. Start it with demo.ps1, which passes the ports and the generated secrets.
// Modules are NOT loaded from build output: install.ps1 uploads them like a deployment would.
using Aspire.Hosting.Yarp;
using Aspire.Hosting.Yarp.Transforms;

var builder = DistributedApplication.CreateBuilder(args);

static string Setting(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
    ? value : throw new InvalidOperationException($"{name} is not set. Start the demo with demo.ps1.");

var IdentityPort = int.Parse(Setting("DEMO_IDENTITY_PORT"));
var GatewayPort = int.Parse(Setting("DEMO_GATEWAY_PORT"));
var ClientPort = int.Parse(Setting("DEMO_CLIENT_PORT"));
var demoPassword = Setting("DEMO_PASSWORD");
var ReadersPort = int.Parse(Setting("DEMO_READERS_PORT"));
var OpenSearchPort = int.Parse(Setting("DEMO_OPENSEARCH_PORT"));
var RedisPort = int.Parse(Setting("DEMO_REDIS_PORT"));
var CorePort = GatewayPort + 1;
var Issuer = $"http://localhost:{IdentityPort}/";
var ClientOrigin = $"http://localhost:{ClientPort}";
var GatewayUrl = $"http://localhost:{GatewayPort}";
var studioFolder = Setting("DEMO_STUDIO_DIR");
// Tenant ids are chosen by the tester, so every <tenant>.localhost name is a site host.
string[] siteHosts = ["*.localhost"];

var clientSecret = builder.AddParameter("elsa-client-secret", Setting("DEMO_ELSA_SECRET"), secret: true);
var organizationSecret = builder.AddParameter("organization-connector-secret", Setting("DEMO_ORGANIZATION_SECRET"), secret: true);
var shiftsSecret = builder.AddParameter("shifts-organization-secret", Setting("DEMO_SHIFTS_SECRET"), secret: true);
var designerSecret = builder.AddParameter("contentdesigner-service-secret", Setting("DEMO_CONTENTDESIGNER_SECRET"), secret: true);
var renderSecret = builder.AddParameter("content-render-secret", Setting("DEMO_CONTENTRENDER_SECRET"), secret: true);
var impersonationSecret = builder.AddParameter("impersonation-secret", Setting("DEMO_IMPERSONATION_SECRET"), secret: true);
var readersSecret = builder.AddParameter("readers-secret", Setting("DEMO_READERS_SECRET"), secret: true);
var readersServerSecret = builder.AddParameter("readers-server-secret", Setting("DEMO_READERS_SERVER_SECRET"), secret: true);
const string OrganizationClient = "organization-connector";
const string ShiftsClient = "shifts-organization";
const string DesignerClient = "contentdesigner-service";
const string RenderClient = "content-render";
const string ReadersClient = "readers-exporter";
// Central Archive: the tenant "archive" is the shared archive; alfajr deposits to it and reads from it.
var archivingSecret = builder.AddParameter("archiving-service-secret", Setting("DEMO_ARCHIVING_SECRET"), secret: true);
const string ArchivingClient = "archiving-service";
const string ArchiveTenant = "archive";

var tenantData = builder.AddPostgres("tenant-data").WithDataVolume("arabicdemo2-data");
var tenantStore = tenantData.AddDatabase("TenantStore", databaseName: "PlaygroundTenants");
var identityDb = tenantData.AddDatabase("identity-db", databaseName: "identity");
var readersDb = tenantData.AddDatabase("readers-db", databaseName: "readers");
var broker = builder.AddRabbitMQ("broker");

// One OpenSearch for the Search module (index prefix "fulldemo") and the Readers service (prefix "readers").
var openSearch = builder.AddContainer("opensearch", "opensearchproject/opensearch", "3.9.0")
    .WithEnvironment("discovery.type", "single-node")
    .WithEnvironment("DISABLE_SECURITY_PLUGIN", "true")
    .WithEnvironment("DISABLE_INSTALL_DEMO_CONFIG", "true")
    .WithEnvironment("OPENSEARCH_JAVA_OPTS", "-Xms640m -Xmx640m")
    .WithVolume("arabicdemo2-opensearch", "/usr/share/opensearch/data")
    .WithHttpEndpoint(port: OpenSearchPort, targetPort: 9200, isProxied: false)
    .WithHttpHealthCheck("/_cluster/health");
var redis = builder.AddContainer("readers-redis", "redis", "8.2")
    .WithEndpoint(port: RedisPort, targetPort: 6379, name: "tcp", isProxied: false);

// MinIO: the SECONDARY storage (connection "minio", for the Storage API). The default stays the local disk: nothing goes
// to MinIO until a platform admin places a tenant or a tier on it. minio-setup makes the bucket and the access key the
// API signs in with (the key pair is in .data/secrets.json). The bucket allows anonymous downloads: development only.
var MinioPort = int.Parse(Setting("DEMO_MINIO_PORT"));
const string MinioImageTag = "RELEASE.2023-03-13T19-46-17Z";
const string MinioRootUser = "minioadmin"; // the setup script creates the access key for this user
const string MinioBucket = "arabicdemo2";
var minioRootPassword = builder.AddParameter("minio-root-password", Setting("DEMO_MINIO_PASSWORD"), secret: true);
var minioAccessKey = builder.AddParameter("minio-access-key", Setting("DEMO_MINIO_ACCESS_KEY"), secret: true);
var minioSecretKey = builder.AddParameter("minio-secret-key", Setting("DEMO_MINIO_SECRET_KEY"), secret: true);
var minio = builder.AddContainer("minio", "minio/minio", MinioImageTag)
    .WithArgs("server", "/data", "--console-address", ":9001")
    .WithEnvironment("MINIO_ROOT_USER", MinioRootUser)
    .WithEnvironment("MINIO_ROOT_PASSWORD", minioRootPassword)
    .WithHttpEndpoint(port: MinioPort, targetPort: 9000, name: "api")
    .WithHttpEndpoint(port: MinioPort + 1, targetPort: 9001, name: "console")
    .WithVolume("arabicdemo2-minio", "/data")
    .WithHttpHealthCheck("/minio/health/live", endpointName: "api");
// The 2023 server image has no mc (and minio/mc can no longer be pulled), so the setup runs the client that the newer
// server image carries: the image the Storage playground uses.
var minioSetup = builder.AddContainer("minio-setup", "minio/minio", "RELEASE.2025-09-07T16-13-09Z")
    .WithEntrypoint("/bin/sh")
    .WithArgs("-c", $$"""
        until mc alias set local http://minio:9000 "$MC_USER" "$MC_PASS";
        do echo "waiting for minio..."; sleep 2; done;
        mc mb --ignore-existing local/{{MinioBucket}};
        mc anonymous set download local/{{MinioBucket}};
        echo "Bucket {{MinioBucket}} created successfully!";
        mc admin accesskey create local minioadmin --access-key "$DEV_ACCESS_KEY" --secret-key "$DEV_SECRET_KEY" --name "DEVELOPMENT_ACCESS_KEY" --description "The default development access key";
        echo "Access Key created successfully!";
        echo "MinIO setup completed!";
    """.ReplaceLineEndings("\n"))
    .WithEnvironment("MC_USER", MinioRootUser)
    .WithEnvironment("MC_PASS", minioRootPassword)
    .WithEnvironment("DEV_ACCESS_KEY", minioAccessKey)
    .WithEnvironment("DEV_SECRET_KEY", minioSecretKey)
    .WaitFor(minio);

// Mail, DEMO_MAIL_SERVER (demo.ps1 -Mail):
//   mailpit (default)  Mailpit catches every email (invitations, set-password links, the mail module's messages) and
//                      shows it in its inbox at http://localhost:<DEMO_MAIL_PORT>; SMTP on the next port.
//   mailu              Mailu (the Platform lab's src/Aspire/Hybird/mailu, Compose project "arabicdemo2-mailu"): webmail at
//                      http://localhost:<DEMO_MAIL_PORT>/webmail and admin at /admin as admin@modular.internal, SMTP (no
//                      login) on the next port. Every recipient lands in the catch-all mailbox admin@modular.internal.
// Nothing leaves the machine either way.
var MailPort = int.Parse(Setting("DEMO_MAIL_PORT"));
var mailServer = (Environment.GetEnvironmentVariable("DEMO_MAIL_SERVER") ?? "mailpit").Trim().ToLowerInvariant();
IResourceBuilder<IResource> mail;
Action<IResourceBuilder<IResourceWithEnvironment>> configureMail;
if (mailServer == "mailu")
{
    var mailuSecretKey = builder.AddParameter("mailu-secret-key", "dev-mailu-secret-key-0001", secret: true);
    var mailuAdminPassword = builder.AddParameter("mailu-admin-password", "dev-mailu-admin", secret: true);
    var mailuFolder = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "Platform", "src", "Aspire", "Hybird", "mailu"));
    mail = builder.AddExecutable("mail", "docker", mailuFolder, "compose", "-p", "arabicdemo2-mailu", "up", "--remove-orphans", "--no-color")
        .WithEnvironment("MAILU_SECRET_KEY", mailuSecretKey)
        .WithEnvironment("MAILU_ADMIN_PASSWORD", mailuAdminPassword)
        .WithEnvironment("MAILU_HTTP_PORT", MailPort.ToString())
        .WithEnvironment("MAILU_SMTP_PORT", (MailPort + 1).ToString())
        .WithHttpEndpoint(port: MailPort, name: "http", isProxied: false)
        .WithUrlForEndpoint("http", url => { url.Url = "/webmail"; url.DisplayText = "Webmail (admin@modular.internal)"; })
        .WithUrl("http://localhost:" + MailPort + "/admin", "Mailu admin")
        .WithHttpHealthCheck("/health", statusCode: 204, endpointName: "http"); // Mailu's front answers 204
    configureMail = service => service
        .WithEnvironment("ConnectionStrings__mail", "smtp://localhost:" + (MailPort + 1))
        .WithEnvironment("Mail__Security", "None")
        .WithEnvironment("Mail__FromAddress", "no-reply@alfajr.local") // not in modular.internal: Mailu's own accounts need a login
        .WithEnvironment("Mail__FromName", "صحيفة الفجر");
}
else
{
    mail = builder.AddContainer("mail", "axllent/mailpit", "v1.34")
        .WithHttpEndpoint(port: MailPort, targetPort: 8025, name: "http", isProxied: false)
        .WithEndpoint(port: MailPort + 1, targetPort: 1025, name: "smtp", isProxied: false)
        .WithEnvironment("MP_SMTP_AUTH_ACCEPT_ANY", "1")
        .WithEnvironment("MP_SMTP_AUTH_ALLOW_INSECURE", "1")
        .WithHttpHealthCheck("/livez", endpointName: "http");
    configureMail = service => service
        .WithEnvironment("ConnectionStrings__mail", "smtp://localhost:" + (MailPort + 1))
        .WithEnvironment("Mail__Security", "None")
        .WithEnvironment("Mail__FromAddress", "no-reply@alfajr.local")
        .WithEnvironment("Mail__FromName", "صحيفة الفجر");
}
var identity = builder.AddProject<Projects.WebApi_Identity_Server>("identity", launchProfileName: null)
    .WithHttpEndpoint(port: IdentityPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("Identity__Issuer", Issuer)
    .WithEnvironment("Identity__BlazorClient__RedirectUris__2", ClientOrigin + "/authentication/login-callback")
    .WithEnvironment("Identity__BlazorClient__PostLogoutRedirectUris__2", ClientOrigin + "/authentication/logout-callback")
    .WithEnvironment("Cors__AllowedOrigins__0", GatewayUrl)
    .WithEnvironment("Cors__AllowedOrigins__1", ClientOrigin)
    .WithEnvironment("Identity__ElsaClient__ClientId", "elsa-workflows")
    .WithEnvironment("Identity__ElsaClient__ClientSecret", clientSecret)
    .WithEnvironment("Identity__ServiceClients__0__ClientId", OrganizationClient)
    .WithEnvironment("Identity__ServiceClients__0__ClientSecret", organizationSecret)
    .WithEnvironment("Identity__ServiceClients__0__DisplayName", "Organization connector")
    .WithEnvironment("Identity__ServiceClients__1__ClientId", ShiftsClient)
    .WithEnvironment("Identity__ServiceClients__1__ClientSecret", shiftsSecret)
    .WithEnvironment("Identity__ServiceClients__1__DisplayName", "Shifts: read Organization's units")
    .WithEnvironment("Identity__ServiceClients__2__ClientId", DesignerClient)
    .WithEnvironment("Identity__ServiceClients__2__ClientSecret", designerSecret)
    .WithEnvironment("Identity__ServiceClients__2__DisplayName", "Content Designer")
    .WithEnvironment("Identity__ServiceClients__3__ClientId", RenderClient)
    .WithEnvironment("Identity__ServiceClients__3__ClientSecret", renderSecret)
    .WithEnvironment("Identity__ServiceClients__3__DisplayName", "Content public renders")
    .WithEnvironment("Identity__ServiceClients__4__ClientId", ReadersClient)
    .WithEnvironment("Identity__ServiceClients__4__ClientSecret", readersSecret)
    .WithEnvironment("Identity__ServiceClients__4__DisplayName", "Readers exporter")
    .WithEnvironment("Identity__ServiceClients__5__ClientId", ArchivingClient)
    .WithEnvironment("Identity__ServiceClients__5__ClientSecret", archivingSecret)
    .WithEnvironment("Identity__ServiceClients__5__DisplayName", "Archiving service")
    // The background deposits ask a token bound to the publication (never to the archive).
    .WithEnvironment("Identity__ServiceClients__5__BoundTenants__0", "alfajr")
    // Index 0 is alfajr, in the identity dev settings demo.ps1 writes.
    .WithEnvironment("Identity__Seed__Tenants__1__Id", ArchiveTenant)
    .WithEnvironment("Identity__Seed__Tenants__1__DisplayName", "الأرشيف المركزي")
    .WithEnvironment("Identity__ImpersonationClient__ClientSecret", impersonationSecret)
    .WithStudioRedirects(GatewayUrl)
    .WithExtraPeople(demoPassword)
    .WithReference(identityDb, connectionName: "identity").WaitFor(identityDb)
    .WithMail(configureMail, mail)
    .WithHttpHealthCheck("/health");

var data = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, ".data"));

const string Org = "Modules__Settings__organization__Organization__";
const string ShiftsOrg = "Modules__Settings__shifts__Shifts__Organization__";
var core = builder.AddProject<Projects.WebApi>("core", launchProfileName: null)
    .WithHttpEndpoint(port: CorePort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true")
    .WithEnvironment("Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command", "Warning")
    .WithEnvironment("Modules__Pool", "core")
    .WithEnvironment("Modules__Role", "Api")
    .WithEnvironment("Modules__Path", Path.Combine(data, "catalog"))
    .WithEnvironment("Modules__Settings__client-modules__ClientModules__Path", Path.Combine(data, "client-modules"))
    // EMPTY START: the Tenancy core module seeds alfajr and globex by default. A blank id is skipped by its seeder.
    .WithEnvironment("Modules__Settings__tenancy__Tenancy__Seed__0__Id", " ")
    .WithEnvironment("Modules__Settings__tenancy__Tenancy__Seed__1__Id", " ")
    .WithReference(broker).WaitFor(broker)
    .WithReference(tenantStore).WaitFor(tenantStore)
    .WithEnvironment("DatabaseServers__TenantStore__Provider", "PostgreSql")
    .WithReference(tenantData)
    .WithEnvironment("DatabaseServers__tenant-data__Provider", "PostgreSql")
    .WithEnvironment("Identity__ElsaClient__ClientId", "elsa-workflows")
    .WithEnvironment("Identity__ElsaClient__ClientSecret", clientSecret)
    .WithEnvironment("Elsa__IdentityAuthority", Issuer)
    .WithEnvironment("Elsa__PlatformApiBaseUrl", GatewayUrl)
    .WithEnvironment("Modules__Settings__elsa__Elsa__PerTenantDatabases", "true")
    .WithEnvironment("Modules__Settings__elsa__Elsa__PressFilter", "true")
    .WithEnvironment("Modules__Settings__storage__Storage__PublicBaseUrl", GatewayUrl)
    .WithEnvironment("Runs__RecordCheckBaseUrl", GatewayUrl)
    .WithEnvironment("Auth__Authority", Issuer)
    .WithEnvironment("Auth__Audience", "modular-webapi")
    .WithEnvironment("Cors__AllowedOrigins__0", ClientOrigin)
    .WithEnvironment("Platform__DeploymentId", "arabicdemo2")
    .WithEnvironment("Tenancy__Seeds__Interval", "00:00:15")
    // Organization: this deployment is the central service and its own connector.
    .WithEnvironment(Org + "Mode", "Central")
    .WithEnvironment(Org + "TrustedIssuers", Issuer)
    .WithEnvironment(Org + "ServiceClients", OrganizationClient)
    .WithEnvironment(Org + "CentralUrl", GatewayUrl + "/api/organization/")
    .WithEnvironment(Org + "TokenEndpoint", Issuer + "connect/token")
    .WithEnvironment(Org + "ClientId", OrganizationClient)
    .WithEnvironment(Org + "ClientScope", "api")
    .WithEnvironment(Org + "ClientSecret", organizationSecret)
    .WithEnvironment(Org + "PollInterval", "00:00:10")
    .WithEnvironment(ShiftsOrg + "BaseUrl", GatewayUrl + "/")
    .WithEnvironment(ShiftsOrg + "TokenEndpoint", Issuer + "connect/token")
    .WithEnvironment(ShiftsOrg + "ClientId", ShiftsClient)
    .WithEnvironment(ShiftsOrg + "ClientScope", "api")
    .WithEnvironment(ShiftsOrg + "ClientSecret", shiftsSecret)
    // Archiving: one host, one setting set. The tenant named here answers the central routes, the others are publications.
    .WithEnvironment("Modules__Settings__archiving__Archiving__CentralTenant", ArchiveTenant)
    .WithEnvironment("Modules__Settings__archiving__Archiving__ServiceAuthority", Issuer)
    .WithEnvironment("Modules__Settings__archiving__Archiving__ServiceClientId", ArchivingClient)
    .WithEnvironment("Modules__Settings__archiving__Archiving__ServiceClientSecret", archivingSecret)
    // The calls between tenants the host allows (none by default): alfajr deposits to and reads from the archive.
    .WithEnvironment("Tenancy__CrossTenant__Grants__0__Caller", "alfajr")
    .WithEnvironment("Tenancy__CrossTenant__Grants__0__Server", ArchiveTenant)
    .WithEnvironment("Tenancy__CrossTenant__Grants__0__Capability", "archive.deposit")
    .WithEnvironment("Tenancy__CrossTenant__Grants__1__Caller", "alfajr")
    .WithEnvironment("Tenancy__CrossTenant__Grants__1__Server", ArchiveTenant)
    .WithEnvironment("Tenancy__CrossTenant__Grants__1__Capability", "archive.read")
    // Service-client secrets are host settings, never written to the module catalog.
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__ServiceClientId", DesignerClient)
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__ServiceClientSecret", designerSecret)
    .WithEnvironment("Modules__Settings__content__Content__Render__ServiceClientId", RenderClient)
    .WithEnvironment("Modules__Settings__content__Content__Render__ServiceClientSecret", renderSecret)
    .WithEnvironment("Modules__Settings__impersonation__Impersonation__Identity__ClientSecret", impersonationSecret)
    .WithEnvironment("Modules__Settings__audience__Audience__TokenKey", Setting("DEMO_AUDIENCE_KEY"))
    .WithEnvironment("Modules__Settings__audience__Audience__SiteBaseUrl", "http://alfajr.localhost:" + GatewayPort)
    .WithEnvironment("Modules__Settings__readers__Readers__ServiceAuthority", Issuer)
    .WithEnvironment("Modules__Settings__readers__Readers__ServiceClientId", ReadersClient)
    .WithEnvironment("Modules__Settings__readers__Readers__ServiceClientSecret", readersSecret)
    // Mail (core module "mail"): members' addresses with the members client (the identity service's Development
    // secret), sent through Mailpit like the identity service's own mail.
    .WithEnvironment("Auth__Members__ClientSecret", "dev-webapi-members-secret")
    .WithMail(configureMail, mail)
    .WithDevGrants()
    .WaitFor(identity)
    .WithHttpHealthCheck("/health");

// The secondary storage connection. Host settings, so the keys never reach the module catalog.
// A deposit into the Central Archive fetches a file that is on a tenant's own connection through a link, and only from hosts
// Storage knows: the configured connections and these. List them in .data\exchange-hosts.txt, one host a line (a tenant's
// own S3 bucket, for example my-bucket.s3.us-east-1.amazonaws.com); there are none by default.
var exchangeHosts = (Environment.GetEnvironmentVariable("DEMO_EXCHANGE_HOSTS") ?? "")
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
for (var i = 0; i < exchangeHosts.Length; i++)
    core.WithEnvironment($"Modules__Settings__storage__Storage__Exchange__AllowedHosts__{i}", exchangeHosts[i]);

const string Minio = "Modules__Settings__storage__Storage__Connections__minio__";
core.WithEnvironment(Minio + "Kind", "S3")
    .WithEnvironment(Minio + "Provider", "MinIO")
    .WithEnvironment(Minio + "ServiceUrl", minio.GetEndpoint("api"))
    .WithEnvironment(Minio + "AccessKey", minioAccessKey)
    .WithEnvironment(Minio + "SecretKey", minioSecretKey)
    .WithEnvironment(Minio + "ForcePathStyle", "true")
    .WaitForCompletion(minioSetup);

// A folder storage connection: a local folder, or a network share given as DEMO_STORAGE_FOLDER (\\server\share\path).
// Host settings only, so nobody using the platform ever types a server path.
var storageFolder = Environment.GetEnvironmentVariable("DEMO_STORAGE_FOLDER") is { Length: > 0 } given
    ? given
    : Path.Combine(builder.AppHostDirectory, ".data", "folder-storage");
Directory.CreateDirectory(storageFolder);
const string Folder = "Modules__Settings__storage__Storage__Connections__folder__";
core.WithEnvironment(Folder + "Kind", "Local")
    .WithEnvironment(Folder + "Root", storageFolder);

// Office documents open in Collabora Online (CODE, the development build); DEMO_OFFICE=off leaves it out. The browser
// loads the editor from port 9980, and the editor calls the WebApi's WOPI endpoints back at host.docker.internal, the only
// WOPI host it accepts. Only the demo's web client may frame it.
if (!string.Equals(Environment.GetEnvironmentVariable("DEMO_OFFICE"), "off", StringComparison.OrdinalIgnoreCase))
{
    const string OfficeUrl = "http://localhost:9980";
    var wopiBase = $"http://host.docker.internal:{CorePort}";
    // The CODE image has no WOPI proof key, and without one the WebApi refuses every call: make one once, kept in .data.
    var proofKey = Path.Combine(builder.AppHostDirectory, ".data", "collabora", "proof_key");
    if (!File.Exists(proofKey))
    {
        Directory.CreateDirectory(Path.GetDirectoryName(proofKey)!);
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        File.WriteAllText(proofKey, rsa.ExportRSAPrivateKeyPem());
    }
    builder.AddContainer("collabora", "collabora/code", "26.04.5.2.1")
        .WithBindMount(proofKey, "/etc/coolwsd/proof_key", isReadOnly: true)
        .WithHttpEndpoint(port: 9980, targetPort: 9980, name: "http")
        .WithEnvironment("aliasgroup1", wopiBase)
        .WithEnvironment("server_name", "localhost:9980")
        .WithEnvironment("dictionaries", "ar en_US en_GB")
        .WithEnvironment("extra_params", $"--o:ssl.enable=false --o:ssl.termination=false --o:net.frame_ancestors={ClientOrigin} --o:welcome.enable=false")
        .WithContainerRuntimeArgs("--cap-add", "MKNOD", "--add-host", "host.docker.internal:host-gateway")
        .WithHttpHealthCheck("/hosting/discovery", endpointName: "http");

    const string Office = "Modules__Settings__storage__Storage__Office__";
    core.WithEnvironment(Office + "Url", OfficeUrl)
        .WithEnvironment(Office + "InternalUrl", OfficeUrl)
        .WithEnvironment(Office + "WopiBaseUrl", wopiBase);
}

var client = builder.AddProject<Projects.ModularBlazor_BlzWebClient>("blzwebclient", launchProfileName: null)
    .WithHttpEndpoint(port: ClientPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development");

var studio = builder.AddProject<Projects.StudioHost>("elsa-studio", launchProfileName: null)
    .WithHttpEndpoint()
    .WithEnvironment("DEMO_STUDIO_DIR", studioFolder);

// The Readers cloud service. For the demo it reads readers.# straight from the platform's own broker (the playground's
// -Direct mode) instead of a second "cloud" broker and a shovel, to save memory.
builder.AddProject<Projects.Readers_Api>("readers-api", launchProfileName: null)
    .WithHttpEndpoint(port: ReadersPort, isProxied: false)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithReference(readersDb, connectionName: "readers").WaitFor(readersDb)
    .WithReference(broker, connectionName: "rabbitmq").WaitFor(broker)
    .WithEnvironment("ConnectionStrings__redis", "localhost:" + RedisPort)
    .WithEnvironment("ConnectionStrings__opensearch", "http://localhost:" + OpenSearchPort)
    .WithEnvironment("Readers__Ingest__Exchange", "integration")
    .WithEnvironment("Readers__ServerSecret", readersServerSecret)
    .WithEnvironment("Readers__Cors__AllowHttpOrigins", "true")
    .WaitFor(openSearch).WaitFor(redis).WaitFor(core);

builder.AddYarp("gateway")
    .WithHostPort(GatewayPort)
    .WithConfiguration(yarp =>
    {
        var coreCluster = yarp.AddCluster("core", new object[] { core.GetEndpoint("http") });
        var clientHost = yarp.AddCluster(client.GetEndpoint("http"));

        yarp.AddRoute("/studio/elsa/{**catch-all}", yarp.AddCluster(studio.GetEndpoint("http")))
            .WithTransformPathRemovePrefix("/studio/elsa")
            .WithTransformResponseHeader("Content-Security-Policy", $"frame-ancestors 'self' {ClientOrigin}", append: false);

        // The demo console (scenes, cast, recorder) is a folder inside the studio static host.
        yarp.AddRoute("/demo/{**catch-all}", yarp.AddCluster(studio.GetEndpoint("http")));
        yarp.AddRoute("/hubs/live", coreCluster);
        yarp.AddRoute("/api/elsa/{**catch-all}", coreCluster);
        yarp.AddRoute("/{**catch-all}", coreCluster);

        // The demo's web reader (console/reader), on a site host so that the Readers service's CORS accepts the page.
        yarp.AddRoute("/reader/{**catch-all}", yarp.AddCluster(studio.GetEndpoint("http"))).WithMatchHosts(siteHosts).WithOrder(-3)
            .WithTransformPathSet("/demo/reader/index.html");
        // The public site on <tenant>.localhost (Module.Site README).
        yarp.AddRoute("/{**catch-all}", coreCluster).WithMatchHosts(siteHosts).WithOrder(-1)
            .WithTransformPathPrefix("/api/site/web")
            .WithTransformRequestHeaderRemove("X-Tenant");
        yarp.AddRoute("/_content/soft.square.net.UI.MudTail/css/{**rest}", clientHost).WithMatchHosts(siteHosts).WithOrder(-2);
        yarp.AddRoute("/api/storage/public/{**catch-all}", coreCluster).WithMatchHosts(siteHosts).WithOrder(-2)
            .WithTransformRequestHeaderRemove("X-Tenant");
        yarp.AddRoute("/api/storage/links/{**catch-all}", coreCluster).WithMatchHosts(siteHosts).WithOrder(-2)
            .WithTransformRequestHeaderRemove("X-Tenant");
    })
    .WithReference(core).WaitFor(core)
    .WithReference(client).WaitFor(client)
    .WithReference(studio).WaitFor(studio);

builder.Build().Run();

internal static class Playground
{
    public static IResourceBuilder<ProjectResource> WithStudioRedirects(this IResourceBuilder<ProjectResource> identity, string gateway)
    {
        foreach (var client in (string[])["ElsaStudioClient", "ElsaViewerClient"])
            identity.WithEnvironment($"Identity__{client}__RedirectUris__0", gateway + "/studio/elsa/authentication/login-callback")
                .WithEnvironment($"Identity__{client}__PostLogoutRedirectUris__0", gateway + "/studio/elsa/authentication/logout-callback");
        return identity;
    }

    // DEVELOPMENT ONLY: the Arabic cast. One member of tenant alfajr per role; the first (alfajr-admin) is the tenant admin.
    // Emails are ASCII, display names are Arabic. docs: "Demo > The cast".
    public static readonly (string Email, string Name, string Role)[] Cast =
    [
        ("alfajr-admin@modular.local", "ليلى المنصور", "tenant-admin"), ("editor@modular.local", "إيهاب السيد", "member"),
        ("moderator@modular.local", "منى الشريف", "member"), ("reporter@modular.local", "يوسف الحداد", "member"),
        ("writer@modular.local", "وفاء كريم", "member"), ("manager@modular.local", "مجدي ناصر", "member"),
        ("desk@modular.local", "دينا فاروق", "member"), ("member@modular.local", "ماجد عادل", "member"),
        ("reviewer@modular.local", "رنا عزيز", "member"), ("sportlead@modular.local", "سمير نبيل", "member"),
        ("designer@modular.local", "هالة منصور", "member"), ("ads@modular.local", "طارق الجمال", "member"),
        ("audience@modular.local", "نادين رشدي", "member"),
    ];

    public static IResourceBuilder<ProjectResource> WithExtraPeople(this IResourceBuilder<ProjectResource> identity, string password)
    {
        // The identity dev config is rewritten by demo.ps1 to hold only the platform admin (seed user 0) and tenant alfajr.
        for (var i = 0; i < Cast.Length; i++)
            identity.WithEnvironment($"Identity__Seed__Users__{i + 1}__Email", Cast[i].Email)
                .WithEnvironment($"Identity__Seed__Users__{i + 1}__Password", password)
                .WithEnvironment($"Identity__Seed__Users__{i + 1}__DisplayName", Cast[i].Name)
                .WithEnvironment($"Identity__Seed__Users__{i + 1}__Memberships__0__Tenant", "alfajr")
                .WithEnvironment($"Identity__Seed__Users__{i + 1}__Memberships__0__Role", Cast[i].Role);
        // The central archive's own administrator, a member of the tenant "archive" only.
        var archive = $"Identity__Seed__Users__{Cast.Length + 1}__";
        identity.WithEnvironment(archive + "Email", "archive-admin@modular.local")
            .WithEnvironment(archive + "Password", password)
            .WithEnvironment(archive + "DisplayName", "أمين الأرشيف")
            .WithEnvironment(archive + "Memberships__0__Tenant", "archive")
            .WithEnvironment(archive + "Memberships__0__Role", "tenant-admin");
        // The platform admin (seed user 0) stays platform-only: with a tenant membership too, its sign-in without a tenant
        // stops at the tenant chooser. alfajr-admin is the tenant admin and holds every grant.
        return identity;
    }

    // Standing grants only for the administrators and the little each person needs outside a shift; the working rights
    // come from shift roles and API grants, so "must not see" checks mean something. member@ gets nothing.
    public static IResourceBuilder<ProjectResource> WithDevGrants(this IResourceBuilder<ProjectResource> pool)
    {
        string[] admin =
        [
            "access.grants.manage", "workflow.view", "workflow.design", "workflow.run", "content.*", "shifts.*",
            "dynamicfields.*", "newsroom.*", "storage.*", "contentdesigner.*", "keywords.*", "org.*",
            "taxonomies.*", "media.*", "archiving.*", "seo.*", "search.*", "ai.*", "readers.*", "audience.*", "ads.*", "geoip.*",
            // Act as any demo member (Impersonation): the admin must hold every right the member holds.
            "impersonation.*"
        ];
        var grants = new (string Email, string[] Permissions)[]
        {
            ("alfajr-admin@modular.local", admin),
            ("reporter@modular.local", ["newsroom.propose", "content.author", "dynamicfields.read", "org.read", "storage.access", "keywords.read", "search.query", "ai.use"]),
            ("moderator@modular.local", ["content.author", "dynamicfields.read", "org.read", "keywords.read", "storage.access", "search.query"]),
            ("writer@modular.local", ["content.author", "dynamicfields.read", "org.read", "storage.access", "keywords.read", "search.query", "ai.use"]),
            ("editor@modular.local", ["dynamicfields.read", "org.read", "search.query", "seo.reports"]),
            ("desk@modular.local", ["dynamicfields.read", "org.read", "storage.access", "keywords.read", "search.query", "seo.reports", "media.access"]),
            ("reviewer@modular.local", ["dynamicfields.read", "org.read"]),
            // The sport desk's head: workflow and NewsRoom rights for the sport press only (seed.ps1, through the API).
            ("sportlead@modular.local", ["dynamicfields.read", "org.read"]),
            ("designer@modular.local", ["content.editor", "dynamicfields.read", "dynamicfields.manage", "contentdesigner.*", "org.read", "storage.access", "keywords.read", "taxonomies.read", "media.access", "seo.reports"]),
            ("ads@modular.local", ["ads.posts", "ads.reports", "ads.settings", "org.read", "storage.access"]),
            ("audience@modular.local", ["audience.read", "audience.manage", "readers.read", "readers.admin", "readers.breaking.send", "org.read"]),
        };
        for (var g = 0; g < grants.Length; g++)
        {
            pool.WithEnvironment($"Access__DevGrants__{g}__Tenant", "alfajr")
                .WithEnvironment($"Access__DevGrants__{g}__Email", grants[g].Email);
            for (var i = 0; i < grants[g].Permissions.Length; i++)
                pool.WithEnvironment($"Access__DevGrants__{g}__Permissions__{i}", grants[g].Permissions[i]);
        }
        // The archive tenant has one account: its administrator.
        var next = $"Access__DevGrants__{grants.Length}__";
        pool.WithEnvironment(next + "Tenant", "archive").WithEnvironment(next + "Email", "archive-admin@modular.local");
        string[] curator = ["access.grants.manage", "archiving.*", "storage.*", "org.read", "users.email.read"];
        for (var i = 0; i < curator.Length; i++) pool.WithEnvironment(next + $"Permissions__{i}", curator[i]);
        return pool;
    }
}

static class DemoMail
{
    /// <summary>The mail server's settings (Mailpit or Mailu), and waiting for it.</summary>
    public static IResourceBuilder<T> WithMail<T>(this IResourceBuilder<T> service, Action<IResourceBuilder<IResourceWithEnvironment>> configure,
        IResourceBuilder<IResource> server) where T : class, IResourceWithEnvironment, IResourceWithWaitSupport
    {
        configure(service);
        return service.WaitFor(server);
    }
}