using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using soft.square.net.WebApi.Contracts.Decisions;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Contracts.Workflows;
using soft.square.net.WebApi.Data.Messaging;
using Xunit;

namespace soft.square.net.WebApi.Modules.Leave.Tests;

/// <summary>The module's own rules, beside the contract.</summary>
public sealed class LeaveRuleTests : IAsyncLifetime
{
    private LeaveHost _host = null!;

    public async ValueTask InitializeAsync() => _host = await LeaveHost.StartAsync();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    [Theory]
    [InlineData(LeaveHost.Manager, LeaveHost.Manager, LeaveHost.Department, 403)] // may not file there
    [InlineData(LeaveHost.Employee, LeaveHost.Manager, "finance", 403)] // not their department
    [InlineData(LeaveHost.Employee, "olga", LeaveHost.Department, 400)] // the approver may not approve there
    [InlineData(LeaveHost.Employee, LeaveHost.Employee, LeaveHost.Department, 400)] // oneself
    [InlineData(LeaveHost.Employee, LeaveHost.Manager, "People/..", 400)]
    public async Task ARequestIsRefusedAndNothingIsAnnounced(string requester, string approver, string department, int status)
    {
        _host.Grants.Add(LeaveHost.Tenant, LeaveHost.Employee, LeaveModule.Approve, LeaveModule.Scope(LeaveHost.Department));

        var answer = await _host.FileAsync(requester, approver, department);

        ((int)answer.StatusCode).ShouldBe(status);
        (await _host.InDatabaseAsync(db => db.Requests.CountAsync())).ShouldBe(0);
        (await _host.InDatabaseAsync(db => db.Set<OutboxMessage>().CountAsync())).ShouldBe(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task NamingAnApproverIsOptional(string? nobody)
    {
        var answer = await _host.FileAsync(approver: nobody);

        answer.StatusCode.ShouldBe(HttpStatusCode.Created);
        var filed = (await answer.Content.ReadFromJsonAsync<LeaveRequestDto>(TestContext.Current.CancellationToken))!;
        filed.Approver.ShouldBeNull();
        var run = LeaveHost.NewRunId();
        (await _host.ConfirmAsync(await _host.NoticeAsync(filed.Id, LeaveModule.Submitted), run)).EnsureSuccessStatusCode();
        (await ApproversOfAsync(filed, run)).Named.ShouldBeNull();
    }

    /// <summary>The engine would not count such a grant, so naming its holder would tell nobody who can answer.</summary>
    [Fact]
    public async Task SomeoneWhoMayApproveOnlyThroughTheWholeTenantCannotBeNamed()
    {
        _host.Grants.Add(LeaveHost.Tenant, "olga", LeaveModule.Approve, AccessScope.Tenant);

        var answer = await _host.FileAsync(approver: "olga");

        answer.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _host.InDatabaseAsync(db => db.Requests.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task TheApproversAreTheDepartmentsWithTheNamedPersonFirstAndWithoutTheRequester()
    {
        var (request, run) = await _host.StartedAsync();

        var approvers = await ApproversOfAsync(request, run);

        approvers.Levels.ShouldHaveSingleItem().ShouldBe([LeaveModule.Scope(LeaveHost.Department)]);
        approvers.Named.ShouldBe(LeaveHost.Manager);
        approvers.Excluded.ShouldBe([LeaveHost.Employee]);
        approvers.Refused.ShouldBeFalse();
    }

    /// <summary>Someone who filed it while acting as the requester decides it neither themselves nor through others.</summary>
    [Fact]
    public async Task WhoeverFiledWhileActingAsTheRequesterIsKeptOutToo()
    {
        var answer = await _host.SendAsync(HttpMethod.Post, "requests", LeaveHost.Employee,
            new NewLeaveRequest(LeaveHost.Department, null, new(2027, 1, 4), new(2027, 1, 8)), actor: "ahmed");
        answer.EnsureSuccessStatusCode();
        var filed = (await answer.Content.ReadFromJsonAsync<LeaveRequestDto>(TestContext.Current.CancellationToken))!;
        var run = LeaveHost.NewRunId();
        (await _host.ConfirmAsync(await _host.NoticeAsync(filed.Id, LeaveModule.Submitted), run)).EnsureSuccessStatusCode();

        (await ApproversOfAsync(filed, run)).Excluded.ShouldBe([LeaveHost.Employee, "ahmed"]);

        _host.Grants.Add(LeaveHost.Tenant, "ahmed", LeaveModule.Approve, LeaveModule.Scope(LeaveHost.Department));
        (await _host.CommandAsync(LeaveHost.Decision(filed, run, "ahmed"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<WorkflowApproversResponse> ApproversOfAsync(LeaveRequestDto request, string run)
    {
        var answer = await _host.ApproversAsync(
            new WorkflowApproversRequest(run, $"leave:request:{request.Id}", request.Department));
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<WorkflowApproversResponse>(TestContext.Current.CancellationToken))!;
    }

    [Fact]
    public async Task ARequestAnnouncesItsStartWithItsRealArea()
    {
        var request = await _host.FiledAsync();

        var notice = await _host.NoticeAsync(request.Id, LeaveModule.Submitted);

        notice.Area.ShouldBe(LeaveHost.Department);
        notice.Record.ShouldBe($"leave:request:{request.Id}");
        notice.Version.ShouldBe(1);
    }

    [Fact]
    public async Task TheStartsAnswerNamesTheWorkflowAndTheVersion()
    {
        var request = await _host.FiledAsync();
        var run = LeaveHost.NewRunId();

        var answer = await _host.ConfirmAsync(await _host.NoticeAsync(request.Id, LeaveModule.Submitted), run);

        var confirmed = (await answer.Content.ReadFromJsonAsync<WorkflowEventConfirmation>(TestContext.Current.CancellationToken))!;
        confirmed.Definition.ShouldBe("leave-request");
        confirmed.RunId.ShouldBe(run);
        confirmed.Area.ShouldBe(LeaveHost.Department);
        // Who approves is not in the payload: the engine asks the approvers route.
        confirmed.Payload!.Value.TryGetProperty("approver", out _).ShouldBeFalse();
        confirmed.Payload!.Value.GetProperty("version").GetInt64().ShouldBe(1);
    }

    [Fact]
    public async Task ARequestWithdrawnBeforeAnyRunStartsNothing()
    {
        var request = await _host.FiledAsync();
        (await _host.SendAsync(HttpMethod.Post, $"requests/{request.Id}/withdraw", LeaveHost.Employee))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var answer = await _host.ConfirmAsync(await _host.NoticeAsync(request.Id, LeaveModule.Submitted), LeaveHost.NewRunId());

        answer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.ReadAsync(request.Id)).RunId.ShouldBeNull();
    }

    [Fact]
    public async Task NobodyDecidesTheirOwnLeave()
    {
        var (request, run) = await _host.StartedAsync();
        // Even with the right to approve in the department.
        _host.Grants.Add(LeaveHost.Tenant, LeaveHost.Employee, LeaveModule.Approve, LeaveModule.Scope(LeaveHost.Department));

        var answer = await _host.CommandAsync(LeaveHost.Decision(request, run, LeaveHost.Employee));

        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain(WorkflowRefusal.Decision);
        (await _host.ReadAsync(request.Id)).State.ShouldBe(LeaveStates.Submitted);
    }

    [Fact]
    public async Task ARejectionIsRecorded()
    {
        var (request, run) = await _host.StartedAsync();

        var answer = await _host.CommandAsync(LeaveHost.Decision(request, run, note: "Short-staffed that week."),
            action: LeaveModule.RejectAction);

        (await answer.Content.ReadFromJsonAsync<WorkflowCommandResponse>(TestContext.Current.CancellationToken))!
            .Outcome.ShouldBe("rejected");
        var stored = await _host.ReadAsync(request.Id);
        (stored.State, stored.DecidedBy, stored.Version).ShouldBe((LeaveStates.Rejected, LeaveHost.Manager, 2));
        stored.DecisionNote.ShouldBe("Short-staffed that week.");
    }

    [Fact]
    public async Task AWithdrawnRequestTakesNoDecision()
    {
        var (request, run) = await _host.StartedAsync();
        (await _host.SendAsync(HttpMethod.Post, $"requests/{request.Id}/withdraw", LeaveHost.Employee))
            .EnsureSuccessStatusCode();

        (await _host.CommandAsync(LeaveHost.Decision(request, run))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        // Also when the engine knows the new version, from the withdrawal's confirmation.
        (await _host.CommandAsync(LeaveHost.Decision(request, run, version: 2))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _host.ReadAsync(request.Id)).State.ShouldBe(LeaveStates.Withdrawn);
    }

    [Fact]
    public async Task AnotherTenantSeesNothingOfARequest()
    {
        var (request, run) = await _host.StartedAsync();
        var notice = await _host.NoticeAsync(request.Id, LeaveModule.Submitted);
        const string other = "globex";
        // The same people hold the same rights there: only the tenant differs.
        _host.Grants.Add(other, LeaveHost.Engine, LeaveModule.Command, AccessScope.Tenant);
        _host.Grants.Add(other, LeaveHost.Manager, LeaveModule.Approve, AccessScope.Tenant);

        (await _host.CommandAsync(LeaveHost.Decision(request, run), tenant: other)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _host.ConfirmAsync(notice, run, tenant: other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.SendAsync(HttpMethod.Get, $"requests/{request.Id}", LeaveHost.Manager, tenant: other))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.SendAsync(HttpMethod.Get, $"run-records/request/{request.Id}/runs/{run}", LeaveHost.Manager, tenant: other))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.ReadAsync(request.Id)).State.ShouldBe(LeaveStates.Submitted);
    }

    [Theory]
    [InlineData(LeaveHost.Employee, "request", true, 204)]
    [InlineData(LeaveHost.Manager, "request", true, 204)]
    [InlineData("olga", "request", true, 404)] // may not see the record
    [InlineData(LeaveHost.Manager, "request", false, 404)] // not the record's run
    [InlineData(LeaveHost.Manager, "post", true, 404)]
    [InlineData(null, "request", true, 401)]
    [InlineData(LeaveHost.Engine, "request", true, 404)] // the workflow identity reads nothing through it
    public async Task TheRunRecordCheck(string? caller, string type, bool theRecordsRun, int status)
    {
        var (request, run) = await _host.StartedAsync();

        var answer = await _host.SendAsync(HttpMethod.Get,
            $"run-records/{type}/{request.Id}/runs/{(theRecordsRun ? run : LeaveHost.NewRunId())}", caller);

        ((int)answer.StatusCode).ShouldBe(status);
    }

    [Fact]
    public async Task WhoSeesAndWithdrawsARequest()
    {
        var request = await _host.FiledAsync();

        (await _host.SendAsync(HttpMethod.Get, $"requests/{request.Id}", "olga")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.SendAsync(HttpMethod.Post, $"requests/{request.Id}/withdraw", "olga")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _host.SendAsync(HttpMethod.Get, $"requests/{request.Id}", LeaveHost.Manager)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _host.SendAsync(HttpMethod.Post, $"requests/{request.Id}/withdraw", LeaveHost.Manager))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// What the engine requires of a provider's default workflow, as far as it can be checked here: the file is in the
    /// module's output, its id starts with the module's id and is the one a start names, and it holds only neutral steps
    /// and this module's own declared ones. The engine checks all of it again when it imports the file.
    /// </summary>
    [Fact]
    public void TheDefaultWorkflowUsesOnlyNeutralStepsAndTheModulesOwn()
    {
        var workflows = LeaveModule.Declared.Workflows!;
        var path = workflows.DefaultWorkflows.ShouldHaveSingleItem();
        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path)))!;

        file["definitionId"]!.GetValue<string>().ShouldBe(LeaveModule.Definition);
        LeaveModule.Definition.ShouldStartWith(LeaveModule.Id + "-");
        file["version"]!.GetValue<int>().ShouldBe(2);

        // The question goes to whoever may approve the record: the key of an action that declares who that is.
        var ask = file["root"]!["activities"]!.AsArray().Single(a => a!["type"]!.GetValue<string>() == "Platform.AskUser")!;
        var approversOf = ask["approversOf"]!["expression"]!["value"]!.GetValue<string>();
        workflows.Action(approversOf, 1)!.ApproversPath.ShouldNotBeNull();
        ask.AsObject().ContainsKey("userId").ShouldBeFalse();
        ask.AsObject().ContainsKey("rolePermission").ShouldBeFalse();
        // Every step that uses the answer takes the same decision permission, as publishing requires.
        workflows.Actions.Select(a => a.DecisionPermission).Distinct().ShouldHaveSingleItem();

        var own = workflows.Actions.Select(a => $"SoftSquare.Providers.Actions.leave.{a.Key}")
            .Concat(workflows.Events.Where(e => e.Kind == WorkflowEventKinds.Signal)
                .Select(e => $"SoftSquare.Providers.Signals.leave.{e.Key}"));
        string[] allowed = ["Elsa.Flowchart", "Elsa.Start", "Elsa.Finish", "Platform.AskUser", .. own];
        var types = file["root"]!["activities"]!.AsArray().Select(a => a!["type"]!.GetValue<string>())
            .Append(file["root"]!["type"]!.GetValue<string>()).ToList();
        types.ShouldBeSubsetOf(allowed);
        types.ShouldContain("Platform.AskUser");
        // Elsa holds a step with several incoming connections until every one of them arrives. The branches here are
        // alternatives, so each ends in a step of its own; a shared end would leave every run waiting.
        file["root"]!["connections"]!.AsArray().Select(c => c!["target"]!["activity"]!.GetValue<string>())
            .ShouldBeUnique();
    }

    [Fact]
    public void EveryDeclaredSchemaCanBeReadByThePlatform()
    {
        var workflows = LeaveModule.Declared.Workflows!;
        var schemas = workflows.Actions.Select(a => a.InputSchema).Concat(workflows.Events.Select(e => e.PayloadSchema));

        foreach (JsonElement? schema in schemas)
        {
            DecisionSchema.TryRead(schema, out _, out var problems);
            problems.ShouldBeEmpty();
        }

        // The engine takes the record's version from the start's payload.
        workflows.Event(LeaveModule.Submitted, 1)!.PayloadSchema!.Value.GetProperty("properties")
            .GetProperty("version").GetProperty("type").GetString().ShouldBe("integer");
    }
}
