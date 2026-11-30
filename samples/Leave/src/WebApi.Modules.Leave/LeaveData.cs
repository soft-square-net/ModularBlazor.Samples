using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.SharedKernel;

namespace soft.square.net.WebApi.Modules.Leave;

public static class LeaveStates
{
    public const string Submitted = "submitted";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
    public const string Withdrawn = "withdrawn";
}

public sealed class LeaveRequest : ITenantOwned
{
    public string Id { get; set; } = "";
    public string TenantId { get; set; } = "";

    /// <summary>The part of the tenant that owns the request: its workflow area. Never changes.</summary>
    public string Department { get; set; } = "";

    public string RequestedBy { get; set; } = "";

    /// <summary>The real person, when someone filed the request while acting as the requester.</summary>
    public string? RequestedByActor { get; set; }

    /// <summary>
    /// Whom the requester asked to be told first, or empty. Naming gives no right: what counts is the permission at the
    /// moment of the decision.
    /// </summary>
    public string Approver { get; set; } = "";

    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string? Reason { get; set; }
    public string State { get; set; } = LeaveStates.Submitted;

    /// <summary>Raised by every change of the request's state; a command names the one it acts on.</summary>
    public long Version { get; set; } = 1;

    /// <summary>The one run that may command this request, stored when the engine confirmed its start.</summary>
    public string? RunId { get; set; }

    public string? DecidedBy { get; set; }
    public string? DecisionNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A happening the module announced, saved with the change that caused it.</summary>
public sealed class LeaveOccurrence : ITenantOwned
{
    public string Id { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string RequestId { get; set; } = "";
    public string Event { get; set; } = "";

    /// <summary>For a start: the run it was given, the same ever after.</summary>
    public string? RunId { get; set; }
}

/// <summary>A workflow command carried out, saved with its change, so sending it again gets the same answer.</summary>
public sealed class LeaveCommand : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string TenantId { get; set; } = "";
    public string CommandId { get; set; } = "";
    public string RequestHash { get; set; } = "";

    /// <summary>The <c>WorkflowCommandResponse</c> as JSON.</summary>
    public string Response { get; set; } = "";

    public DateTimeOffset AppliedAt { get; set; }
}

public class LeaveDbContext(DbContextOptions<LeaveDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => LeaveModule.Id;

    // The outbox: a notice is saved in the same transaction as the change it announces, and sent after it.
    protected override bool UsesIntegrationEvents => true;

    public DbSet<LeaveRequest> Requests => Set<LeaveRequest>();
    public DbSet<LeaveOccurrence> Occurrences => Set<LeaveOccurrence>();
    public DbSet<LeaveCommand> Commands => Set<LeaveCommand>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeaveRequest>(request =>
        {
            request.ToTable("requests");
            request.Property(r => r.Id).HasMaxLength(64).ValueGeneratedNever();
            request.Property(r => r.Department).HasMaxLength(64);
            request.Property(r => r.RequestedBy).HasMaxLength(128);
            request.Property(r => r.RequestedByActor).HasMaxLength(128);
            request.Property(r => r.Approver).HasMaxLength(128);
            request.Property(r => r.Reason).HasMaxLength(500);
            request.Property(r => r.State).HasMaxLength(16);
            request.Property(r => r.Version).IsConcurrencyToken();
            request.Property(r => r.RunId).HasMaxLength(128);
            request.Property(r => r.DecidedBy).HasMaxLength(128);
            request.Property(r => r.DecisionNote).HasMaxLength(500);
            request.HasIndex(r => new { r.TenantId, r.RequestedBy });
        });
        modelBuilder.Entity<LeaveOccurrence>(occurrence =>
        {
            occurrence.ToTable("occurrences");
            occurrence.Property(o => o.Id).HasMaxLength(64).ValueGeneratedNever();
            occurrence.Property(o => o.RequestId).HasMaxLength(64);
            occurrence.Property(o => o.Event).HasMaxLength(64);
            // Of two confirmations of a start at once, one stores its run id and the other finds the row changed.
            occurrence.Property(o => o.RunId).HasMaxLength(128).IsConcurrencyToken();
        });
        modelBuilder.Entity<LeaveCommand>(command =>
        {
            command.ToTable("commands");
            command.Property(c => c.Id).ValueGeneratedNever();
            command.Property(c => c.CommandId).HasMaxLength(128);
            command.Property(c => c.RequestHash).HasMaxLength(64);
            command.HasIndex(c => new { c.TenantId, c.CommandId }).IsUnique();
        });
    }
}

/// <summary>Design time, one migration set per engine (Migrations/&lt;Provider&gt;): add migrations with src/WebApi/scripts/Add-Migration.ps1.</summary>
internal sealed class LeaveDesignTimeFactory : IDesignTimeDbContextFactory<LeaveDbContext>
{
    public LeaveDbContext CreateDbContext(string[] args) =>
        new(TenantDbDesignTime.Options<LeaveDbContext>(args), TenantDbDesignTime.Tenant);
}
