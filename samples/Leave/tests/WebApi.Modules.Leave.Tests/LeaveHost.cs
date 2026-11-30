using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Contracts.Workflows;
using soft.square.net.WebApi.Data.Messaging;

namespace soft.square.net.WebApi.Modules.Leave.Tests;

/// <summary>
/// The module's real routes on a test server. What the platform's host provides is stood in for: sign-in (a header
/// names the caller), the tenant (<c>X-Tenant</c>), grants, the domain's identity, and the outbox, which here too only
/// adds a row to the module's context, so a notice is saved with its change or not at all.
/// </summary>
public sealed class LeaveHost : IAsyncDisposable
{
    public const string Engine = "workflow-hr";
    public const string Tenant = "acme";
    public const string Employee = "emma";
    public const string Manager = "maya";
    public const string Department = "people";

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"leave-{Guid.NewGuid():n}.db");
    private WebApplication _app = null!;

    public Grants Grants { get; } = new();

    public static async Task<LeaveHost> StartAsync()
    {
        var host = new LeaveHost();
        await host.StartCoreAsync();
        return host;
    }

    private async Task StartCoreAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var services = builder.Services;
        services.AddHttpContextAccessor();
        services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, HeaderSignIn>("test", null);
        services.AddAuthorization();
        services.AddSingleton(Grants);
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<ITenantContext, HeaderTenant>();
        services.AddScoped<IAccessScopes, TestAccess>();
        services.AddScoped<IGrantStore, TestGrantStore>();
        services.AddSingleton<IWorkflowIdentities, HrIdentity>();
        services.AddDbContext<LeaveDbContext>(options => options.UseSqlite($"Data Source={_database};Default Timeout=30"));
        services.AddScoped<IIntegrationEvents, OutboxRows>();
        services.AddLeaveServices();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        new LeaveEndpoints().AddRoutes(_app.MapGroup($"/api/{LeaveModule.Id}"));
        await _app.StartAsync();

        await InDatabaseAsync(async db =>
        {
            await db.Database.EnsureCreatedAsync();
            return await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        });

        Reset();
    }

    /// <summary>The rights of the happy path, in the tenant: whatever an earlier check took away comes back.</summary>
    public void Reset()
    {
        Grants.Add(Tenant, Engine, LeaveModule.Command, AccessScope.Tenant);
        Grants.Add(Tenant, Employee, LeaveModule.Submit, LeaveModule.Scope(Department));
        Grants.Add(Tenant, Manager, LeaveModule.Approve, LeaveModule.Scope(Department));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        SqliteConnection.ClearAllPools();
        File.Delete(_database);
    }

    public async Task<T> InDatabaseAsync<T>(Func<LeaveDbContext, Task<T>> work, string tenant = Tenant)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = new LeaveDbContext(scope.ServiceProvider.GetRequiredService<DbContextOptions<LeaveDbContext>>(),
            new FixedTenant(tenant));
        return await work(db);
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? caller, object? body = null,
        string tenant = Tenant, string? actor = null)
    {
        using var client = _app.GetTestClient();
        var request = new HttpRequestMessage(method, $"/api/{LeaveModule.Id}/{path}");
        if (caller is not null) request.Headers.Add("X-Test-User", caller);
        if (actor is not null) request.Headers.Add("X-Test-Actor", actor);
        request.Headers.Add("X-Tenant", tenant);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    public Task<HttpResponseMessage> FileAsync(string requester = Employee, string? approver = Manager,
        string department = Department, string tenant = Tenant) =>
        SendAsync(HttpMethod.Post, "requests", requester,
            new NewLeaveRequest(department, approver, new(2027, 1, 4), new(2027, 1, 8), "Family"), tenant);

    public async Task<LeaveRequestDto> FiledAsync()
    {
        var answer = await FileAsync();
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<LeaveRequestDto>())!;
    }

    /// <summary>The notice the module put in its outbox for a request's happening.</summary>
    public async Task<WorkflowSignal> NoticeAsync(string requestId, string happening, string tenant = Tenant)
    {
        var rows = await InDatabaseAsync(db => db.Set<OutboxMessage>().AsNoTracking().ToListAsync(), tenant);
        return rows.Select(r => IntegrationEnvelope.Parse(r.Envelope))
            .Where(e => e.TenantId == tenant && e.Type == WorkflowSignal.TypeOf(LeaveModule.Id))
            .Select(e => e.DataAs<WorkflowSignal>())
            .Single(n => n.Event == happening && n.Record.EndsWith(":" + requestId, StringComparison.Ordinal));
    }

    public Task<HttpResponseMessage> ConfirmAsync(WorkflowSignal notice, string runId, string caller = Engine,
        string tenant = Tenant, string? area = null) =>
        SendAsync(HttpMethod.Post, $"workflow/requests/{notice.Record.Split(':')[2]}/{notice.Event}", caller,
            new WorkflowEventConfirmRequest(notice.Occurrence, runId, notice.Record, area ?? notice.Area), tenant);

    /// <summary>A filed request whose start the engine confirmed.</summary>
    public async Task<(LeaveRequestDto Request, string RunId)> StartedAsync()
    {
        var request = await FiledAsync();
        var runId = NewRunId();
        (await ConfirmAsync(await NoticeAsync(request.Id, LeaveModule.Submitted), runId)).EnsureSuccessStatusCode();
        return (request, runId);
    }

    public static string NewRunId() => "wr" + Guid.NewGuid().ToString("n");

    public static WorkflowCommandEnvelope Decision(LeaveRequestDto request, string runId, string person = Manager,
        long version = 1, string? note = null) =>
        new(Guid.NewGuid().ToString("n"), runId, $"leave:request:{request.Id}", request.Department, version,
            new(person, "task1"), note is null ? null : JsonSerializer.SerializeToElement(new { note }));

    public Task<HttpResponseMessage> CommandAsync(WorkflowCommandEnvelope command, string caller = Engine,
        string tenant = Tenant, string action = LeaveModule.ApproveAction) =>
        SendAsync(HttpMethod.Post, $"workflow/requests/{command.Record.Split(':')[2]}/{action}", caller, command, tenant);

    public Task<HttpResponseMessage> ApproversAsync(WorkflowApproversRequest asked, string caller = Engine,
        string tenant = Tenant) =>
        SendAsync(HttpMethod.Post, $"workflow/requests/{asked.Record.Split(':')[2]}/approvers", caller, asked, tenant);

    public Task<LeaveRequest> ReadAsync(string id) =>
        InDatabaseAsync(db => db.Requests.AsNoTracking().SingleAsync(r => r.Id == id));

    private sealed class HeaderSignIn(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(Request.Headers["X-Test-User"].ToString() is { Length: > 0 } user
                ? AuthenticateResult.Success(new(new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim("sub", user)], "test")), "test"))
                : AuthenticateResult.NoResult());
    }

    private sealed class HeaderTenant(IHttpContextAccessor http) : ITenantContext
    {
        public TenantInfo? Tenant => http.HttpContext?.Request.Headers["X-Tenant"].ToString() is { Length: > 0 } id
            ? new FixedTenant(id).Tenant
            : null;

        public string? ResolvedBy => "header";
    }

    private sealed class FixedTenant(string id) : ITenantContext
    {
        public TenantInfo? Tenant { get; } = new(id, id, TenantStatus.Active, [], "test", id);
        public string? ResolvedBy => "test";
    }

    private sealed class HrIdentity : IWorkflowIdentities
    {
        public string? ClientIdOf(string domain) => domain == LeaveModule.Domain ? Engine : null;
    }

    private sealed class TestAccess(IHttpContextAccessor http, ITenantContext tenant, Grants grants) : IAccessScopes
    {
        public string? UserId => http.HttpContext?.User.FindFirst("sub")?.Value;

        public string? ActorId => http.HttpContext?.Request.Headers["X-Test-Actor"].ToString() is { Length: > 0 } actor
            ? actor
            : null;

        private string Here => tenant.Tenant!.Id;

        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) =>
            Task.FromResult(grants.Scopes(Here, UserId, permission).Any());

        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes,
            CancellationToken ct = default) => UserHasPermissionAsync(UserId!, permission, resourceScopes, ct);

        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>([.. grants.Scopes(Here, UserId, permission)]);

        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<bool> UserHasPermissionAsync(string userId, string permission,
            IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) =>
            Task.FromResult(grants.Scopes(Here, userId, permission)
                .Any(scope => scope == AccessScope.Tenant || resourceScopes.Contains(scope)));
    }

    /// <summary>The platform's grant store, for the one thing the module does with it: reading a user's grants.</summary>
    private sealed class TestGrantStore(ITenantContext tenant, Grants grants) : IGrantStore
    {
        public Task<IReadOnlyList<AccessGrant>> ListAsync(string? userId = null, string? source = null,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AccessGrant>>([.. grants.Of(tenant.Tenant!.Id, userId!).Select(g =>
                new AccessGrant(Guid.NewGuid(), tenant.Tenant!.Id, userId!, g.Permission, g.Scope, null, null,
                    GrantSources.Standing, DateTimeOffset.UtcNow, null))]);

        public Task<AccessGrant> AddAsync(NewGrant grant, string source = GrantSources.Standing,
            CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> RevokeAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<int> EndAsync(string userId, string source, DateTimeOffset at, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task ReplaceSourceAsync(string source, IReadOnlyCollection<NewGrant> grants1,
            CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class PermissionHandler(IAccessScopes access) : AuthorizationHandler<PermissionRequirement>
    {
        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
            PermissionRequirement requirement)
        {
            foreach (var permission in requirement.AnyOf)
                if (await access.HasPermissionAsync(permission))
                {
                    context.Succeed(requirement);
                    return;
                }
        }
    }

    private sealed class OutboxRows(LeaveDbContext db, ITenantContext tenant) : IIntegrationEvents
    {
        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null,
            string? orgId = null)
        {
            var envelope = new IntegrationEnvelope(Guid.NewGuid(), type, tenant.Tenant!.Id, subject, DateTimeOffset.UtcNow,
                Guid.NewGuid().ToString("n"), LeaveModule.Id,
                JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions), orgId, unitPath);
            db.Set<OutboxMessage>().Add(new OutboxMessage
            {
                Id = envelope.Id, Type = type, TenantId = envelope.TenantId, OccurredAt = envelope.OccurredAt,
                Envelope = JsonSerializer.Serialize(envelope, IntegrationEnvelope.JsonOptions)
            });
            return envelope;
        }
    }
}

public sealed class Grants
{
    private readonly ConcurrentDictionary<(string Tenant, string User, string Permission, string Scope), bool> _all = new();

    public void Add(string tenant, string user, string permission, string scope) => _all[(tenant, user, permission, scope)] = true;

    public void Remove(string tenant, string user, string permission)
    {
        foreach (var key in _all.Keys.Where(k => k.Tenant == tenant && k.User == user && k.Permission == permission))
            _all.TryRemove(key, out _);
    }

    public IEnumerable<(string Permission, string Scope)> Of(string tenant, string user) =>
        _all.Keys.Where(k => k.Tenant == tenant && k.User == user).Select(k => (k.Permission, k.Scope));

    public IEnumerable<string> Scopes(string tenant, string? user, string permission) =>
        _all.Keys.Where(k => k.Tenant == tenant && k.User == user && k.Permission == permission).Select(k => k.Scope);
}
