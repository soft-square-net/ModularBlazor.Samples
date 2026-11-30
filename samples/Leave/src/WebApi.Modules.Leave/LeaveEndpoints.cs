using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using soft.square.net.WebApi.Contracts.Runs;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Contracts.Workflows;

namespace soft.square.net.WebApi.Modules.Leave;

/// <summary>The module's routes, under <c>/api/leave</c>. Each needs a tenant.</summary>
public sealed class LeaveEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // People. What they may do depends on the request's department, so it is checked in LeaveRequests.
        app.MapPost("/requests", async (NewLeaveRequest wanted, LeaveRequests requests, CancellationToken ct) =>
            {
                var (request, problem) = await requests.FileAsync(wanted, ct);
                return problem is null
                    ? Results.Created($"requests/{request!.Id}", LeaveRequestDto.Of(request))
                    : Answer(problem);
            })
            .RequireAuthorization();

        app.MapGet("/requests", (LeaveRequests requests, CancellationToken ct) => requests.MineAsync(ct))
            .RequireAuthorization();

        app.MapGet("/requests/{id}", async (string id, LeaveRequests requests, CancellationToken ct) =>
                await requests.FindVisibleAsync(id, ct) is { } request
                    ? Results.Ok(LeaveRequestDto.Of(request))
                    : Results.NotFound())
            .RequireAuthorization();

        app.MapPost("/requests/{id}/withdraw", async (string id, LeaveRequests requests, CancellationToken ct) =>
            {
                var (request, problem) = await requests.WithdrawAsync(id, ct);
                return problem is null ? Results.Ok(LeaveRequestDto.Of(request!)) : Answer(problem);
            })
            .RequireAuthorization();

        // The run record check: may this caller see the run of this record? The same rule as the request's own page,
        // and only for the run stored on it. One "no" for every reason (IRunRecordAccess).
        app.MapGet("/" + IRunRecordAccess.Route,
                async (string type, string id, string runId, LeaveRequests requests, CancellationToken ct) =>
                    type == LeaveModule.RecordType && await requests.FindVisibleAsync(id, ct) is { RunId: { } stored }
                    && stored == runId
                        ? Results.NoContent()
                        : Results.NotFound())
            .RequireAuthorization();

        // The workflow engine of the domain "hr". The permission is the first gate; the guards make the real checks.
        foreach (var action in new[] { LeaveModule.ApproveAction, LeaveModule.RejectAction })
            MapDecision(app, action);

        app.MapPost("/workflow/requests/{id}/approvers", (string id, WorkflowApproversRequest asked,
                    WorkflowApproversGuard guard, LeaveWorkflowRecords records, LeaveDbContext db, CancellationToken ct) =>
                LeaveWorkflow.ApproversAsync(id, asked, guard, records, db, ct))
            .RequirePermission(LeaveModule.Command);

        foreach (var happening in new[] { LeaveModule.Submitted, LeaveModule.Withdrawn })
            MapConfirm(app, happening);
    }

    private static void MapDecision(IEndpointRouteBuilder app, string action) =>
        app.MapPost($"/workflow/requests/{{id}}/{action}", (string id, WorkflowCommandEnvelope command,
                    WorkflowCommandGuard guard, LeaveWorkflowRecords records, LeaveDbContext db, CancellationToken ct) =>
                LeaveWorkflow.DecideAsync(action, id, command, guard, records, db, ct))
            .RequirePermission(LeaveModule.Command);

    private static void MapConfirm(IEndpointRouteBuilder app, string happening) =>
        app.MapPost($"/workflow/requests/{{id}}/{happening}", (string id, WorkflowEventConfirmRequest asked,
                    WorkflowEventGuard guard, LeaveWorkflowRecords records, LeaveDbContext db, CancellationToken ct) =>
                LeaveWorkflow.ConfirmAsync(happening, id, asked, guard, records, db, ct))
            .RequirePermission(LeaveModule.Command);

    private static IResult Answer(LeaveProblem problem) => Results.Problem(problem.Detail, statusCode: problem.Status);
}
