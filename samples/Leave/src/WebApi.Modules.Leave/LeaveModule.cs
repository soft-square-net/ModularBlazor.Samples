using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Contracts.Workflows;
using soft.square.net.WebApi.Data;

namespace soft.square.net.WebApi.Modules.Leave;

/// <summary>
/// Sample workflow provider outside the newsroom. A person files a leave request; the module tells the workflows of the
/// domain <c>hr</c>; the workflow asks whoever may approve the request; the module says who that is, and carries out the
/// answer after checking for itself who sent it and whose decision it is. Nothing in the engine is specific to leave.
/// </summary>
public sealed class LeaveModule : IRuntimeModule
{
    public const string Id = "leave";
    public const string Domain = "hr";
    public const string RecordType = "request";

    /// <summary>For the domain's workflow identity only: confirm this module's events and send it commands.</summary>
    public const string Command = "leave.workflow.command";

    /// <summary>File a leave request, in a department.</summary>
    public const string Submit = "leave.request.submit";

    /// <summary>See and decide the leave requests of a department.</summary>
    public const string Approve = "leave.request.approve";

    /// <summary>
    /// Two actions rather than one with the result as input: a workflow cannot then record an approval for a person who
    /// answered "reject" by mapping a wrong value.
    /// </summary>
    public const string ApproveAction = "approve";
    public const string RejectAction = "reject";
    public const string Submitted = "submitted";
    public const string Withdrawn = "withdrawn";

    /// <summary>The workflow a new request starts: the id in <c>Workflows/leave-request.v1.json</c>.</summary>
    public const string Definition = "leave-request";

    /// <summary>
    /// A department of the tenant: the <b>area</b> of a leave request, and the scope (<c>department:{key}</c>) that
    /// grants on it use.
    /// </summary>
    public static string Scope(string department) => AccessScope.Of("department", department);

    public static ModuleManifest Declared { get; } = new(Id, "Leave", "1.1.0", Id)
    {
        Description = "Sample: leave requests, decided through a workflow of the domain 'hr'.",
        Permissions =
        [
            new(Command, "For the HR workflow identity only: confirm leave events and send workflow commands.")
                { BlockedWhileActing = true },
            new(Submit, "File and withdraw one's own leave requests (grant it per department)."),
            new(Approve, "See and decide leave requests (grant it per department).")
        ],
        Workflows = new(new(Domain, Titles("Human resources", "الموارد البشرية")), Command)
        {
            RecordTypes = [new(RecordType, Titles("Leave request", "طلب إجازة"))],
            Actions =
            [
                Decision(ApproveAction, "approved", Titles("Approve the leave request", "اعتماد طلب الإجازة"),
                    Titles("Approved", "معتمدة")) with
                {
                    // Who may decide: "Ask user" in a workflow names this action ("Approvers of this record").
                    ApproversPath = "workflow/requests/{id}/approvers"
                },
                Decision(RejectAction, "rejected", Titles("Reject the leave request", "رفض طلب الإجازة"),
                    Titles("Rejected", "مرفوضة"))
            ],
            Events =
            [
                new(Submitted, 1, RecordType, WorkflowEventKinds.Start, "workflow/requests/{id}/submitted",
                    Titles("Leave requested", "طُلبت إجازة"))
                {
                    // "version" is how the engine learns which version of the record its first command acts on. Who
                    // approves is not here: the engine asks the approvers route when it needs to know.
                    PayloadSchema = Schema("""
                        { "type": "object", "required": ["version"], "properties": { "version": { "type": "integer" } } }
                        """)
                },
                new(Withdrawn, 1, RecordType, WorkflowEventKinds.Signal, "workflow/requests/{id}/withdrawn",
                    Titles("Leave request withdrawn", "سُحب طلب الإجازة"))
                {
                    PayloadSchema = Schema("""
                        { "type": "object", "required": ["version"], "properties": { "version": { "type": "integer" } } }
                        """)
                }
            ],
            DefaultWorkflows = ["Workflows/leave-request.v2.json"]
        }
    };

    public ModuleManifest Manifest => Declared;

    public void ConfigureServices(IServiceCollection services, IConfiguration settings)
    {
        services.AddTenantDbContext<LeaveDbContext>();
        services.AddIntegrationEvents<LeaveDbContext>(options => options.Source = Id);
        services.AddLeaveServices();
    }

    /// <summary>An action that records a person's decision. Both need the same permission.</summary>
    private static WorkflowActionDefinition Decision(string key, string outcome, Dictionary<string, string> titles,
        Dictionary<string, string> outcomeTitles) =>
        new(key, 1, RecordType, $"workflow/requests/{{id}}/{key}", titles, [new(outcome, outcomeTitles)])
        {
            DecisionPermission = Approve,
            DecisionRequired = true,
            InputSchema = Schema("""
                {
                  "type": "object",
                  "properties": {
                    "note": { "type": "string", "maxLength": 500, "x-titles": { "en": "Note", "ar": "ملاحظة" } }
                  }
                }
                """)
        };

    private static Dictionary<string, string> Titles(string en, string ar) => new() { ["en"] = en, ["ar"] = ar };

    // Cloned: the host copies the declaration after the document that read it is gone.
    private static JsonElement Schema(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}

public static class LeaveServices
{
    /// <summary>The module's own services over its DbContext; the platform's guards are used as they are.</summary>
    public static IServiceCollection AddLeaveServices(this IServiceCollection services)
    {
        services.AddScoped<LeaveRequests>();
        services.AddScoped<LeaveWorkflowRecords>();
        services.AddScoped<WorkflowCommandGuard>();
        services.AddScoped<WorkflowEventGuard>();
        services.AddScoped<WorkflowApproversGuard>();
        return services;
    }
}
