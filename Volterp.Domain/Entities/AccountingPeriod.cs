using Volterp.Domain.Abstractions;
using Volterp.Domain.Enums;

namespace Volterp.Domain.Entities;

/// <summary>A period of the accounting calendar: the window a closing entry closes.</summary>
public class AccountingPeriod : AuditEntity, ITenantScoped
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }

    public DateOnly From { get; set; }
    public DateOnly To { get; set; }

    public AccountingPeriodStatus Status { get; set; } = AccountingPeriodStatus.Open;

    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public Guid? ClosedEntryId { get; set; }

    public DateTime? ReopenedAt { get; set; }
    public Guid? ReopenedBy { get; set; }
    public string? ReopenReason { get; set; }

    public JournalEntry? ClosedEntry { get; set; }

    /// <summary>The closing entry moves the result of the period into the equity.</summary>
    public void Close(DateTime closedAt, Guid? closedBy, Guid closedEntryId)
    {
        Status = AccountingPeriodStatus.Closed;
        ClosedAt = closedAt;
        ClosedBy = closedBy;
        ClosedEntryId = closedEntryId;
    }

    /// <summary>A closed period is reopened only by an explicit admin action, and the reason is kept.</summary>
    public void Reopen(DateTime reopenedAt, Guid? reopenedBy, string reason)
    {
        Status = AccountingPeriodStatus.Open;
        ReopenedAt = reopenedAt;
        ReopenedBy = reopenedBy;
        ReopenReason = reason;
    }
}
