using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Decisions;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Runs;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Contracts.Workflows;

namespace soft.square.net.WebApi.Modules.Leave;

/// <param name="Approver">Optional: whom to tell first. Others who may approve in the department may still decide.</param>
public sealed record NewLeaveRequest(string Department, string? Approver, DateOnly From, DateOnly To, string? Reason = null);

public sealed record LeaveRequestDto(
    string Id, string Department, string RequestedBy, string? Approver, DateOnly From, DateOnly To, string? Reason,
    string State, long Version, string? RunId, string? DecidedBy, string? DecisionNote, DateTimeOffset CreatedAt)
{
    public static LeaveRequestDto Of(LeaveRequest r) => new(r.Id, r.Department, r.RequestedBy,
        r.Approver.Length > 0 ? r.Approver : null, r.From, r.To, r.Reason, r.State, r.Version, r.RunId, r.DecidedBy, r.DecisionNote, r.CreatedAt);
}

/// <summary>Why a person's request was refused, with the status to answer.</summary>
public sealed record LeaveProblem(int Status, string Detail);

/// <summary>
/// What people do with leave requests. A change that workflows care about saves its occurrence and its notice (in the
/// outbox) with it, in one transaction.
/// </summary>
public sealed partial class LeaveRequests(
    LeaveDbContext db, IAccessScopes access, IGrantStore grants, IIntegrationEvents events, TimeProvider? clock = null)
{
    private TimeProvider Clock => clock ?? TimeProvider.System;

    public async Task<(LeaveRequest? Request, LeaveProblem? Problem)> FileAsync(NewLeaveRequest wanted, CancellationToken ct)
    {
        if (access.UserId is not { } me) return Refused(401, "Sign in to file a leave request.");
        if (wanted.Department is not { } department || !DepartmentKey().IsMatch(department))
            return Refused(400, "department: a lowercase letter, then at most 63 of a-z, 0-9 and '-'.");
        // Before anything is said about other people: may the caller file in this department at all?
        string[] scopes = [LeaveModule.Scope(department)];
        if (!await access.HasPermissionAsync(LeaveModule.Submit, scopes, ct))
            return Refused(403, "You may not file leave requests in this department.");
        if (wanted.To < wanted.From) return Refused(400, "to is before from.");
        if (wanted.Reason?.Length > 500) return Refused(400, "reason: at most 500 characters.");

        var request = new LeaveRequest
        {
            Id = NewId(), Department = department, RequestedBy = me, RequestedByActor = access.ActorId,
            Approver = wanted.Approver ?? "", From = wanted.From, To = wanted.To, Reason = wanted.Reason,
            CreatedAt = Clock.GetUtcNow()
        };
        if (request.Approver.Length > 0 && !await MayBeNamedAsync(request, ct))
            return Refused(400, "approver: someone else who may approve leave in this department, or nobody.");
        db.Requests.Add(request);
        Announce(request, LeaveModule.Submitted);
        await db.SaveChangesAsync(ct);
        return (request, null);
    }

    public async Task<(LeaveRequest? Request, LeaveProblem? Problem)> WithdrawAsync(string id, CancellationToken ct)
    {
        var request = await FindVisibleAsync(id, ct);
        if (request is null) return Refused(404, "There is no such leave request.");
        if (request.RequestedBy != access.UserId
            || !await access.HasPermissionAsync(LeaveModule.Submit, [LeaveModule.Scope(request.Department)], ct))
            return Refused(403, "Only its requester withdraws a leave request.");
        if (request.State != LeaveStates.Submitted) return Refused(409, $"The request is already {request.State}.");

        request.State = LeaveStates.Withdrawn;
        request.Version++;
        Announce(request, LeaveModule.Withdrawn);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Refused(409, "The request changed meanwhile: read it again."); }
        return (request, null);
    }

    /// <summary>The request when the caller may see it: their own, or one of a department they approve for.</summary>
    public async Task<LeaveRequest?> FindVisibleAsync(string id, CancellationToken ct)
    {
        if (access.UserId is not { } me) return null;
        var request = await db.Requests.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return null;
        return request.RequestedBy == me
               || await access.HasPermissionAsync(LeaveModule.Approve, [LeaveModule.Scope(request.Department)], ct)
            ? request
            : null;
    }

    public async Task<IReadOnlyList<LeaveRequestDto>> MineAsync(CancellationToken ct)
    {
        if (access.UserId is not { } me) return [];
        var mine = await db.Requests.AsNoTracking().Where(r => r.RequestedBy == me).ToListAsync(ct);
        return [.. mine.OrderByDescending(r => r.CreatedAt).Select(LeaveRequestDto.Of)];
    }

    /// <summary>Who never decides about the request: its requester, and whoever filed it while acting as them.</summary>
    internal static IReadOnlyList<string> MayNotDecide(LeaveRequest request) =>
        [.. new[] { request.RequestedBy, request.RequestedByActor }.OfType<string>().Distinct()];

    // The rule the engine applies to an answer, so that nobody is named who could not give one: a grant for the whole
    // tenant does not count there, which IAccessScopes.UserHasPermissionAsync does not tell apart.
    private async Task<bool> MayBeNamedAsync(LeaveRequest request, CancellationToken ct)
    {
        if (!RunRecordRef.IsSafeId(request.Approver)) return false;
        var rule = new ApproverRule(LeaveModule.Approve, [[LeaveModule.Scope(request.Department)]])
            { Excluded = MayNotDecide(request) };
        return ApproverAccess.Qualifies(
            rule, await grants.ListAsync(request.Approver, null, ct), request.Approver, Clock.GetUtcNow());
    }

    private void Announce(LeaveRequest request, string happening)
    {
        var occurrence = new LeaveOccurrence { Id = NewId(), RequestId = request.Id, Event = happening };
        db.Occurrences.Add(occurrence);
        var record = new RunRecordRef(LeaveModule.Id, LeaveModule.RecordType, request.Id).ToString();
        // Only a notice: which event, of which record, in which area. The engine asks the confirm route for the rest.
        events.Publish(WorkflowSignal.TypeOf(LeaveModule.Id),
            new WorkflowSignal(happening, 1, record, request.Department, occurrence.Id), record);
    }

    private static (LeaveRequest?, LeaveProblem?) Refused(int status, string detail) => (null, new(status, detail));

    private static string NewId() => Guid.NewGuid().ToString("n");

    [GeneratedRegex(@"^[a-z][a-z0-9-]{0,63}\z")]
    private static partial Regex DepartmentKey();
}
