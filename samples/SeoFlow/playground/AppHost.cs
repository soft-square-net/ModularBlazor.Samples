// SEO whole-flow playground: the platform with every module of the SEO flow installed together, for checking the flow
// end to end in the browser (README.md):
//
//   DynamicFields   post kinds, blocks and their displays (DynamicFields.Rendering)
//   Storage         images and their renditions; blobs on the local disk in playground/.data/blobs
//   Content         posts, the publish gate (IPublishCheck), the server render, the post page hosting the SEO panel
//   ContentDesigner the studio hosting the SEO panel; the canvas draws blocks through their default display
//   Keywords        concepts (the post's keywords) and create-concept from a suggested name
//   Taxonomies      terms, for the Term picker
//   Seo             the SEO policy, the checks (POST /api/seo/check, the "seo" publish check), the SEO panel, keyword
//                   links, the link graph, related posts, suggestions and the orphan report
//   Ai              "Suggest with AI": a keyword suggester on request, answered by a fake Ollama (FakeOllama.cs) unless
//                   Playground:Ai names a real one (Playground:Ai=off leaves Ai out)
//   Impersonation   "Act as": acme-admin acts as the writer or the editor, so nobody types a password
//   Site            the public site: language folders, home, section and tag pages, redirects, hosts, and the crawl
//                   files it forwards to Seo (its own plain ones without Seo)
//
//   postgres ─► identity (5090)    tenant store + tenant databases + identity database, one server
//            └► webapi (5080)  ◄── blzwebclient (5070)
//                      ▲
//                      └── site gateway (5085): http://acme.localhost:5085/ → /api/site/web/ (Module.Site's README)
//
// Each module is loaded from the Debug build output of its checkout in the workspace (<workspace>/Module.<Name>, see
// SeoFlow.Playground.csproj) or from Playground:<Name>=<checkout>, through the platform's Development-only
// Modules:Local and ClientModules:Local: every start installs what changed. Build each checkout first (README.md).
//
// A deployment without Module.Seo: --Playground:Seo=off starts the same platform without it, on catalogs of its own
// (the platform has no per-tenant module switch yet), so posts publish as before.
// An environment that may not be indexed: --Playground:Indexable=false (the platform's Indexing:Indexable).
// Short list pages, to see ?page= with few posts: --Playground:ListPageSize=3 (Module.Site's Site:ListPageSize).
//
// It uses the same fixed ports as every module playground and the platform's Hybird lab (the client and identity are
// registered for them): stop those first. The site gateway takes 5085. Data stays in the Docker volume
// "seoflow-playground-data" (Playground:Volume names another) and in playground/.data.

using System.Reflection;
using Aspire.Hosting.Yarp;
using Aspire.Hosting.Yarp.Transforms;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

const int IdentityPort = 5090;
const int WebApiPort = 5080;
const int ClientPort = 5070;
const int SitePort = 5085;
// The site's host name: the acme tenant's host in the platform's Development tenant seeds, which browsers resolve to
// this machine.
const string SiteHost = "acme.localhost";
var siteOrigin = $"http://{SiteHost}:{SitePort}";
var indexable = !string.Equals(builder.Configuration["Playground:Indexable"], "false", StringComparison.OrdinalIgnoreCase);
var listPageSize = int.TryParse(builder.Configuration["Playground:ListPageSize"], out var size) ? size : 20;
var volume = builder.Configuration["Playground:Volume"] is { Length: > 0 } volumeSetting ? volumeSetting : "seoflow-playground-data";
const string Issuer = "http://localhost:5090/";
const string ClientOrigin = "http://localhost:5070";

// Content's own service client, for public renders (an anonymous reader's page needs the post's field from DynamicFields,
// which answers signed-in callers only). A new secret on every start; the identity service updates the client. It needs
// dynamicfields.read in acme, a grant written once (README.md, "Grants").
const string RenderClient = "content-render";
var renderClientSecret = "Dev-" + Guid.NewGuid().ToString("N");

var withSeo = !string.Equals(builder.Configuration["Playground:Seo"], "off", StringComparison.OrdinalIgnoreCase);

// Module.Ai's model: "fake" (the default) starts FakeOllama on FakeOllamaPort; a URL is a real Ollama; "off" leaves Ai out.
const int FakeOllamaPort = 5095;
var ai = builder.Configuration["Playground:Ai"] is { Length: > 0 } aiSetting ? aiSetting : "fake";
var withAi = withSeo && !string.Equals(ai, "off", StringComparison.OrdinalIgnoreCase);
var fakeAi = withAi && string.Equals(ai, "fake", StringComparison.OrdinalIgnoreCase);
if (fakeAi) FakeOllama.Start(FakeOllamaPort);

var tenantData = builder.AddPostgres("tenant-data")
    .WithDataVolume(volume)
    .WithPgAdmin();
var tenantStore = tenantData.AddDatabase("TenantStore", databaseName: "PlaygroundTenants");
var identityDb = tenantData.AddDatabase("identity-db", databaseName: "identity");

// The identity service's Development settings seed admin@, acme-admin@ and editor@. The flow needs a writer too: one
// more acme member, whose password nobody needs (acme-admin acts as them), so it is a new random value on every start.
var identity = builder.AddProject<Projects.WebApi_Identity_Server>("identity", launchProfileName: null)
    .WithHttpEndpoint(port: IdentityPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("Identity__Issuer", Issuer)
    .WithEnvironment("Identity__Seed__Users__3__Email", "writer@modular.local")
    .WithEnvironment("Identity__Seed__Users__3__DisplayName", "Wafa Writer")
    .WithEnvironment("Identity__Seed__Users__3__Password", "Dev-" + Guid.NewGuid().ToString("N") + "-Aa1!")
    .WithEnvironment("Identity__Seed__Users__3__Memberships__0__Tenant", "acme")
    .WithEnvironment("Identity__Seed__Users__3__Memberships__0__Role", "member")
    .WithEnvironment("Identity__ServiceClients__0__ClientId", RenderClient)
    .WithEnvironment("Identity__ServiceClients__0__ClientSecret", renderClientSecret)
    .WithEnvironment("Identity__ServiceClients__0__DisplayName", "Content public renders")
    .WithReference(identityDb, connectionName: "identity").WaitFor(identityDb)
    .WithHttpHealthCheck("/health");

var data = Metadata("PlaygroundData");
var suffix = withSeo ? "" : "-noseo";
const string ClientLocal = "Modules__Settings__client-modules__ClientModules__Local__";
var webApi = builder.AddProject<Projects.WebApi>("webapi", launchProfileName: null)
    .WithHttpEndpoint(port: WebApiPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithEnvironment("Modules__Pool", "playground")
    .WithEnvironment("Modules__Role", "Api")
    .WithEnvironment("Modules__Path", Path.Combine(data, "modules" + suffix))
    .WithEnvironment("Modules__Settings__client-modules__ClientModules__Path", Path.Combine(data, "client-modules" + suffix))
    .WithReference(tenantStore).WaitFor(tenantStore)
    .WithEnvironment("DatabaseServers__TenantStore__Provider", "PostgreSql")
    .WithReference(tenantData)
    .WithEnvironment("DatabaseServers__tenant-data__Provider", "PostgreSql")
    .WithEnvironment("Auth__Authority", Issuer)
    .WithEnvironment("Auth__Audience", "modular-webapi")
    .WithEnvironment("Cors__AllowedOrigins__0", ClientOrigin)
    // Impersonation's identity client and the WebApi's members client: their secrets from the identity service's own
    // Development settings, so no secret is written in this repo.
    .WithEnvironment("Modules__Settings__impersonation__Impersonation__Identity__ClientSecret", IdentityDevSetting("Identity:ImpersonationClient:ClientSecret"))
    .WithEnvironment("Auth__Members__ClientSecret", IdentityDevSetting("Identity:MembersClient:ClientSecret"))
    .WithEnvironment("Modules__Settings__storage__Storage__Local__Root", Path.Combine(data, "blobs"))
    // The public site the post pages belong to (the site gateway): its address gives them a canonical, hreflang and AMP
    // link. The playground's pages are indexable unless Playground:Indexable=false (outside Production the platform marks
    // every page noindex unless told otherwise). AMP is Module.Seo's publication profile's setting.
    .WithEnvironment("Modules__Settings__content__Content__Render__SiteBaseUrl", siteOrigin)
    .WithEnvironment("Modules__Settings__content__Content__Render__SiteName", "Example News")
    .WithEnvironment("Modules__Settings__content__Content__Render__AssetOrigin", siteOrigin)
    .WithEnvironment("Indexing__Indexable", indexable ? "true" : "false")
    // Module.Site reads Content, ContentDesigner and Seo through the gateway (here the WebApi itself).
    .WithEnvironment("Modules__Settings__site__Site__ApiBaseUrl", "http://localhost:" + WebApiPort)
    .WithEnvironment("Modules__Settings__site__Site__ListPageSize", listPageSize.ToString(System.Globalization.CultureInfo.InvariantCulture))
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__SiteBaseUrl", siteOrigin)
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__AssetUrlTemplate", "/api/storage/public/{tenant}/{id}")
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__ServiceAuthority", Issuer)
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__ServiceClientId", RenderClient)
    .WithEnvironment("Modules__Settings__contentdesigner__ContentDesigner__ServiceClientSecret", renderClientSecret)
    .WithEnvironment("Modules__Settings__content__Content__Render__ServiceAuthority", Issuer)
    .WithEnvironment("Modules__Settings__content__Content__Render__ServiceClientId", RenderClient)
    .WithEnvironment("Modules__Settings__content__Content__Render__ServiceClientSecret", renderClientSecret)
    // Module.Ai calls Content, DynamicFields and Keywords through the gateway (here the WebApi itself), and its model.
    .WithEnvironment("Modules__Settings__ai__Ai__ApiBaseUrl", "http://localhost:" + WebApiPort)
    .WithEnvironment("Modules__Settings__ai__Ai__Ollama__Endpoint", fakeAi ? "http://localhost:" + FakeOllamaPort : withAi ? ai : "")
    .WithEnvironment("Modules__Settings__ai__Ai__Ollama__ChatModel", fakeAi ? FakeOllama.Model : "qwen3:8b")
    // A suggester (Ai's) may wait on a model: more than the 15 seconds a provider gets by default.
    .WithEnvironment("Providers__Timeout", "00:01:30")
    .WaitFor(identity)
    .WithHttpHealthCheck("/health");

// Development only (Access:DevGrants): standing grants written the first time each person calls the API in acme.
//   acme-admin  everything of these modules, and "Act as" (impersonation.*), so they can act as the two below
//   writer@     writes and publishes their posts, and arranges them in the studio (dynamicfields.displays: Check renders drafts); never content.publish-override
//               Everyone who arranges (contentdesigner.arrange) also holds dynamicfields.displays.draft: the studio's Templates
//               pane saves a field's current look as a template (a display draft) through DynamicFields' own dialog.
//   editor@     the desk: publishes anyone's posts, and content.publish-override (publish anyway, with a reason)
var grants = new Dictionary<string, List<string>>
{
    ["acme-admin@modular.local"] = ["impersonation.*", "users.email.read", "access.grants.manage"],
    ["writer@modular.local"] = [],
    ["editor@modular.local"] = [],
};

// The modules, in the order they are installed (the API clients before the UIs that use them).
//   Name, id, client parts (a part ending in '/' is a folder: the UI and its private assemblies), and the grants.
var modules = new (string Name, string Id, string[] ClientParts, string Admin, string[] Writer, string[] Editor)[]
{
    ("DynamicFields", "dynamicfields", ["WebApi.Modules.DynamicFields.Client", "Module.DynamicFields/client-module/"],
        "dynamicfields.*", ["dynamicfields.read", "dynamicfields.displays", "dynamicfields.displays.draft"],
        ["dynamicfields.read", "dynamicfields.displays", "dynamicfields.displays.draft"]),
    ("Storage", "storage", ["WebApi.Modules.Storage.Client", "Module.Storage", "Module.Storage.Shares"],
        "storage.*", ["storage.access"], ["storage.access"]),
    ("Content", "content", ["WebApi.Modules.Content.Client", "Module.Content"],
        "content.*", ["content.author", "content.publish"], ["content.author", "content.review", "content.publish", "content.publish-override", "content.richtext.full"]),
    ("ContentDesigner", "contentdesigner", ["WebApi.Modules.ContentDesigner.Client", "Module.ContentDesigner/"],
        "contentdesigner.*", ["contentdesigner.read", "contentdesigner.arrange", "contentdesigner.publish"],
        ["contentdesigner.read", "contentdesigner.arrange", "contentdesigner.publish"]),
    ("Keywords", "keywords", ["WebApi.Modules.Keywords.Client", "Module.Keywords"],
        "keywords.*", ["keywords.read"], ["keywords.read", "keywords.manage"]),
    ("Taxonomies", "taxonomies", ["WebApi.Modules.Taxonomies.Client", "Module.Taxonomies"],
        "taxonomies.*", ["taxonomies.read"], ["taxonomies.read"]),
    ("Seo", "seo", ["WebApi.Modules.Seo.Client", "Module.Seo"], "seo.*", [], ["seo.reports", "seo.cornerstones"]),
    ("Ai", "ai", ["WebApi.Modules.Ai.Client", "Module.Ai"], "ai.*", ["ai.use"], ["ai.use"]),
    ("Impersonation", "impersonation", ["WebApi.Modules.Impersonation.Client", "Module.Impersonation"], "impersonation.*", [], []),
    // Server only: the public site has no client part and no permissions.
    ("Site", "site", [], "", [], []),
};

foreach (var (name, id, clientParts, admin, writer, editor) in modules)
{
    if (id == "seo" && !withSeo)
    {
        Console.WriteLine("Seo: left out (Playground:Seo=off).");
        continue;
    }
    if (id == "ai" && !withAi)
    {
        Console.WriteLine("Ai: left out (Playground:Ai=off, or no Seo).");
        continue;
    }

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
    foreach (var (part, path) in parts)
        webApi.WithEnvironment(ClientLocal + part, path);
    if (admin.Length > 0) grants["acme-admin@modular.local"].Add(admin);
    grants["writer@modular.local"].AddRange(writer);
    grants["editor@modular.local"].AddRange(editor);
}

var g = 0;
foreach (var (email, permissions) in grants)
{
    webApi.WithEnvironment($"Access__DevGrants__{g}__Tenant", "acme")
        .WithEnvironment($"Access__DevGrants__{g}__Email", email);
    for (var i = 0; i < permissions.Count; i++)
        webApi.WithEnvironment($"Access__DevGrants__{g}__Permissions__{i}", permissions[i]);
    g++;
}

// The site's own host: the routes of Module.Site's README. A site route never carries a client's X-Tenant, so the host
// name alone chooses the tenant; the order values stay below every other route's.
builder.AddYarp("site")
    .WithHostPort(SitePort)
    .WithConfiguration(yarp =>
    {
        var api = yarp.AddCluster("webapi", new object[] { webApi.GetEndpoint("http") });
        yarp.AddRoute("/{**catch-all}", api).WithOrder(-1)
            .WithTransformPathPrefix("/api/site/web")
            .WithTransformRequestHeaderRemove("X-Tenant");
        yarp.AddRoute("/_content/{**catch-all}", api).WithOrder(-2);
        foreach (var path in (string[])["/api/storage/public/{**catch-all}", "/api/storage/links/{**catch-all}"])
            yarp.AddRoute(path, api).WithOrder(-2).WithTransformRequestHeaderRemove("X-Tenant");
    })
    .WithReference(webApi).WaitFor(webApi);

builder.AddProject<Projects.ModularBlazor_BlzWebClient>("blzwebclient", launchProfileName: null)
    .WithHttpEndpoint(port: ClientPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WaitFor(identity)
    .WaitFor(webApi);

builder.Build().Run();

// A client part's build output: "X" is bin/Debug/net10.0/soft.square.net.X.dll; "X/" the folder bin/Debug/net10.0/;
// "X/sub/" the folder bin/Debug/net10.0/sub/.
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

// Paths the project file computes (AssemblyMetadata in SeoFlow.Playground.csproj).
static string Metadata(string key) =>
    Assembly.GetEntryAssembly()!.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value!;
