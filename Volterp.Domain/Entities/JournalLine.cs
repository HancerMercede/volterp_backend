using Volterp.Domain.Abstractions;
using Volterp.Domain.ValueObjects;

namespace Volterp.Domain.Entities;

/// <summary>A line of a journal entry: it carries one side only, debit or credit.</summary>
public class JournalLine : ITenantScoped
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public Guid JournalEntryId { get; set; }
    public Guid AccountId { get; set; }

    /// <summary>The cost centre the line is attributed to: it is optional.</summary>
    public Guid? CostCenterId { get; set; }

    public string? Description { get; set; }

    private decimal _debit;
    private decimal _credit;

    /// <summary>The amount enters the ledger rounded once; the rule lives in the domain, not in the caller.</summary>
    public decimal Debit
    {
        get => _debit;
        set => _debit = LedgerAmount.Round(value);
    }

    public decimal Credit
    {
        get => _credit;
        set => _credit = LedgerAmount.Round(value);
    }

    public JournalEntry JournalEntry { get; set; } = null!;
}
