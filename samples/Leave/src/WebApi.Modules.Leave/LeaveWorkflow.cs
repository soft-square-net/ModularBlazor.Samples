using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Runs;
using soft.square.net.WebApi.Contracts.Workflows;

namespace soft.square.net.WebApi.Modules.Leave;

/// <summary>What the platform's guards read of a leave request, in the current tenant.</summary>
public sealed class LeaveWorkflowRecords(LeaveDbContext db) : IWorkflowCommandRecords
{
    public async Task<WorkflowRecordState?> FindRecordAsync(RunRecordRef record, CancellationToken ct) =>
        await db.Requests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == record.Id, ct) is { } request
            ? new WorkflowRecordState(request.RunId, request.Department, [LeaveModule.Scope(request.Department)])
            : null;

    public async Task<AppliedWorkflowCommand?> FindAppliedAsync(string commandId, CancellationToken ct) =>
        await db.Commands.AsNoTracking().SingleOrDefaultAsync(c => c.CommandId == commandId, ct) is { } applied
            ? new AppliedWorkflowCommand(applied.RequestHash,
                JsonSerializer.Deserialize<WorkflowCommandResponse>(applied.Response, JsonSerializerOptions.Web)!)
            : null;
}

/// <summary>
/// The module's side of the workflow contract. The platform's guards make the shared checks first (who calls, the
/// command id, the record's run and area, the person who decided); what is left here is the module's own data.
/// </summary>
public static class LeaveWorkflow
{
    /// <summary>The actions <c>approve</c> and <c>reject</c>, v1.</summary>
    public static async Task<IResult> DecideAsync(string action, string id, WorkflowCommandEnvelope? command,
        WorkflowCommandGuard guard, LeaveWorkflowRecords records, LeaveDbContext db, CancellationToken ct)
    {
        var check = await guard.CheckAsync(LeaveModule.Declared, new(action, 1, id, command), records, ct);
        if (check.Refusal is { } refusal) return refusal.ToResult();
        if (check.Replay is { } replay) return Results.Ok(replay);
        var accepted = check.Accepted!;
        var envelope = accepted.Command;

        var request = await db.Requests.SingleAsync(r => r.Id == accepted.Record.Id, ct);
        // The guard checked the person's permission. That nobody decides their own leave is this module's rule.
        var decider = envelope.Decision!.UserId;
        if (LeaveRequests.MayNotDecide(request).Contains(decider, StringComparer.OrdinalIgnoreCase))
            return new WorkflowRefusal(StatusCodes.Status403Forbidden, WorkflowRefusal.Decision,
                "Nobody decides their own leave request.").ToResult();
        if (request.Version != envelope.ExpectedVersion || request.State != LeaveStates.Submitted)
            return Results.Problem($"The request is {request.State}, version {request.Version}.",
                statusCode: StatusCodes.Status409Conflict);

        // The new state, which is also the outcome the action declares, follows from which action was called.
        var result = action == LeaveModule.ApproveAction ? LeaveStates.Approved : LeaveStates.Rejected;
        request.State = result;
        request.DecidedBy = decider;
        request.DecisionNote = envelope.Input is { ValueKind: JsonValueKind.Object } input &&
                               input.TryGetProperty("note", out var note) && note.ValueKind == JsonValueKind.String
            ? note.GetString()
            : null;
        request.Version++;
        var response = new WorkflowCommandResponse(result, request.Version);
        db.Commands.Add(new LeaveCommand
        {
            CommandId = envelope.CommandId, RequestHash = accepted.RequestHash,
            Response = JsonSerializer.Serialize(response, JsonSerializerOptions.Web), AppliedAt = DateTimeOffset.UtcNow
        });

        // One transaction: the unique command id and the request's version decide between two saves at once.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await records.FindAppliedAsync(envelope.CommandId, ct) is { } done && done.RequestHash == accepted.RequestHash)
                return Results.Ok(done.Response with { Replayed = true });
            return Results.Problem("The request changed meanwhile.", statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Ok(response);
    }

    /// <summary>
    /// The approvers route of <c>approve</c>: whoever holds the approve permission on the request's department now, never
    /// the requester or whoever filed it while acting as them. The engine applies the rule; the answer grants nothing.
    /// <para>
    /// There is one level, the department: this sample has no tree of units. A module that has one lists the record's
    /// scopes nearest first. It may also refuse one person's choice here (<c>refused</c>), for a limit on days, say.
    /// </para>
    /// </summary>
    public static async Task<IResult> ApproversAsync(string id, WorkflowApproversRequest? asked,
        WorkflowApproversGuard guard, LeaveWorkflowRecords records, LeaveDbContext db, CancellationToken ct)
    {
        var check = await guard.CheckAsync(LeaveModule.Declared, new(LeaveModule.ApproveAction, 1, id, asked), records, ct);
        if (check.Refusal is { } refusal) return refusal.ToResult();
        var accepted = check.Accepted!;

        var request = await db.Requests.AsNoTracking().SingleAsync(r => r.Id == accepted.Record.Id, ct);
        return Results.Ok(accepted.Answer(
            [[LeaveModule.Scope(request.Department)]],
            request.Approver.Length > 0 ? request.Approver : null,
            LeaveRequests.MayNotDecide(request)));
    }

    /// <summary>The confirm route of the events <c>submitted</c> (start) and <c>withdrawn</c> (signal).</summary>
    public static async Task<IResult> ConfirmAsync(string happening, string id, WorkflowEventConfirmRequest? asked,
        WorkflowEventGuard guard, LeaveWorkflowRecords records, LeaveDbContext db, CancellationToken ct)
    {
        var check = await guard.CheckAsync(LeaveModule.Declared, new(happening, 1, id, asked), records, ct);
        if (check.Refusal is { } refusal) return refusal.ToResult();
        var accepted = check.Accepted!;
        var starts = accepted.Event.Kind == WorkflowEventKinds.Start;

        // Only what this module raised, for this record.
        var occurrence = await db.Occurrences.SingleOrDefaultAsync(o => o.Id == accepted.Request.Occurrence, ct);
        if (occurrence is null || occurrence.RequestId != accepted.Record.Id || occurrence.Event != happening)
            return WorkflowRefusal.NotConfirmed.ToResult();
        var request = await db.Requests.SingleAsync(r => r.Id == accepted.Record.Id, ct);

        if (starts && occurrence.RunId is null)
        {
            // Decided or withdrawn before any workflow asked: there is nothing left to start.
            if (request.State != LeaveStates.Submitted) return WorkflowRefusal.NotConfirmed.ToResult();
            occurrence.RunId = request.RunId = accepted.Request.RunId;
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException)
            {
                // Someone else's id, or a withdrawal, came first: answer what is stored, or ask to be asked again.
                db.ChangeTracker.Clear();
                occurrence = await db.Occurrences.AsNoTracking().SingleAsync(o => o.Id == accepted.Request.Occurrence, ct);
                if (occurrence.RunId is null)
                    return Results.Problem("The request changed meanwhile.", statusCode: StatusCodes.Status409Conflict);
                request = await db.Requests.AsNoTracking().SingleAsync(r => r.Id == accepted.Record.Id, ct);
            }
        }

        var payload = JsonSerializer.SerializeToElement(new { version = request.Version });
        return Results.Ok(new WorkflowEventConfirmation(
            starts ? occurrence.RunId! : accepted.Request.RunId,
            accepted.Record.ToString(),
            request.Department,
            starts ? LeaveModule.Definition : null,
            payload));
    }
}
