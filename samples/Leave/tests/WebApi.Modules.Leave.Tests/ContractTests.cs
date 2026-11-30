using System.Net.Http.Json;
using soft.square.net.WebApi.Contracts;
using soft.square.net.WebApi.Contracts.Workflows;
using soft.square.net.WebApi.Workflows.Testing;
using Xunit;

namespace soft.square.net.WebApi.Modules.Leave.Tests;

/// <summary>The platform's contract test kit, over the module's real routes: once per action and per event.</summary>
public sealed class ContractTests : IAsyncLifetime
{
    private LeaveHost _host = null!;

    public async ValueTask InitializeAsync() => _host = await LeaveHost.StartAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    [Theory]
    [InlineData(LeaveModule.ApproveAction)]
    [InlineData(LeaveModule.RejectAction)]
    public Task AnActionMeetsTheCommandContract(string action) =>
        WorkflowCommandContract.VerifyAsync(new DecideHarness(_host, action), TestContext.Current.CancellationToken);

    [Fact]
    public Task TheApproversRouteMeetsItsContract() =>
        WorkflowApproversContract.VerifyAsync(new ApproversHarness(_host), TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(LeaveModule.Submitted)]
    [InlineData(LeaveModule.Withdrawn)]
    public Task AnEventMeetsTheEventContract(string happening) =>
        WorkflowEventContract.VerifyAsync(new EventHarness(_host, happening), TestContext.Current.CancellationToken);

    private static async Task<string> SnapshotOf(LeaveHost host, string record)
    {
        var id = record.Split(':')[2];
        var request = await host.ReadAsync(id);
        return $"{request.State}/{request.Version}/{request.RunId}/{request.DecidedBy}";
    }

    private sealed class ApproversHarness(LeaveHost host) : IWorkflowApproversHarness
    {
        public ModuleManifest Manifest => LeaveModule.Declared;
        public string ActionKey => LeaveModule.ApproveAction;
        public int ActionVersion => 1;
        public string EngineId => LeaveHost.Engine;

        public async Task<WorkflowApproversContractCase> ArrangeAsync(CancellationToken ct)
        {
            host.Reset();
            var (request, run) = await host.StartedAsync();
            var (other, _) = await host.StartedAsync();
            return new($"leave:request:{request.Id}", run, request.Department, $"leave:request:{other.Id}", "finance",
                [LeaveHost.Employee]);
        }

        public async Task<WorkflowApproversReply> SendAsync(string callerId, WorkflowApproversRequest request,
            CancellationToken ct)
        {
            var answer = await host.ApproversAsync(request, callerId);
            return new((int)answer.StatusCode, answer.IsSuccessStatusCode
                ? await answer.Content.ReadFromJsonAsync<WorkflowApproversResponse>(ct)
                : null);
        }

        public Task<string> SnapshotAsync(string record, CancellationToken ct) => SnapshotOf(host, record);

        public Task RevokeEngineAsync(WorkflowApproversContractCase @case, CancellationToken ct)
        {
            host.Grants.Remove(LeaveHost.Tenant, LeaveHost.Engine, LeaveModule.Command);
            return Task.CompletedTask;
        }
    }

    private sealed class DecideHarness(LeaveHost host, string action) : IWorkflowCommandHarness
    {
        public ModuleManifest Manifest => LeaveModule.Declared;
        public string ActionKey => action;
        public int ActionVersion => 1;
        public string EngineId => LeaveHost.Engine;

        public async Task<WorkflowContractCase> ArrangeAsync(CancellationToken ct)
        {
            host.Reset();
            var (request, run) = await host.StartedAsync();
            var (other, _) = await host.StartedAsync();
            return new(LeaveHost.Decision(request, run), $"leave:request:{other.Id}", "finance", "olga");
        }

        public async Task<WorkflowContractReply> SendAsync(string callerId, WorkflowCommandEnvelope command,
            CancellationToken ct)
        {
            var answer = await host.CommandAsync(command, callerId, action: action);
            return new((int)answer.StatusCode, answer.IsSuccessStatusCode
                ? await answer.Content.ReadFromJsonAsync<WorkflowCommandResponse>(ct)
                : null);
        }

        public Task<string> SnapshotAsync(string record, CancellationToken ct) => SnapshotOf(host, record);

        public Task RevokeDeciderAsync(WorkflowContractCase @case, CancellationToken ct)
        {
            host.Grants.Remove(LeaveHost.Tenant, LeaveHost.Manager, LeaveModule.Approve);
            return Task.CompletedTask;
        }

        public Task RevokeEngineAsync(WorkflowContractCase @case, CancellationToken ct)
        {
            host.Grants.Remove(LeaveHost.Tenant, LeaveHost.Engine, LeaveModule.Command);
            return Task.CompletedTask;
        }
    }

    private sealed class EventHarness(LeaveHost host, string happening) : IWorkflowEventHarness
    {
        public ModuleManifest Manifest => LeaveModule.Declared;
        public string EventKey => happening;
        public int EventVersion => 1;
        public string EngineId => LeaveHost.Engine;

        public async Task<WorkflowEventContractCase> ArrangeAsync(CancellationToken ct)
        {
            host.Reset();
            if (happening == LeaveModule.Submitted)
            {
                var filed = await host.FiledAsync();
                var another = await host.FiledAsync();
                return new(await host.NoticeAsync(filed.Id, happening), null, $"leave:request:{another.Id}", "finance");
            }

            var (request, run) = await host.StartedAsync();
            var (other, _) = await host.StartedAsync();
            (await host.SendAsync(HttpMethod.Post, $"requests/{request.Id}/withdraw", LeaveHost.Employee))
                .EnsureSuccessStatusCode();
            return new(await host.NoticeAsync(request.Id, happening), run, $"leave:request:{other.Id}", "finance");
        }

        public async Task<WorkflowEventReply> SendAsync(string callerId, WorkflowEventConfirmRequest request,
            CancellationToken ct)
        {
            // The route's id is the record's, also when the request names something the module does not have.
            var id = request.Record.Split(':')[2];
            var answer = await host.SendAsync(HttpMethod.Post, $"workflow/requests/{id}/{happening}", callerId, request);
            return new((int)answer.StatusCode, answer.IsSuccessStatusCode
                ? await answer.Content.ReadFromJsonAsync<WorkflowEventConfirmation>(ct)
                : null);
        }

        public Task<string> SnapshotAsync(string record, CancellationToken ct) => SnapshotOf(host, record);

        public Task RevokeEngineAsync(WorkflowEventContractCase @case, CancellationToken ct)
        {
            host.Grants.Remove(LeaveHost.Tenant, LeaveHost.Engine, LeaveModule.Command);
            return Task.CompletedTask;
        }
    }
}
