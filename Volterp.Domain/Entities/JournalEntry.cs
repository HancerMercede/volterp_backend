using MapFlow;
using Volterp.Domain.Abstractions;
using Volterp.Domain.Enums;

namespace Volterp.Domain.Entities;

/// <summary>A journal entry: the header of a double-entry posting.</summary>
public class JournalEntry : AuditEntity, ITenantScoped, IMapFrom<JournalEntry>
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>The business date the entry belongs to, never the UTC instant.</summary>
    public DateOnly BusinessDate { get; set; }

    public string Description { get; set; } = string.Empty;
    public JournalEntryStatus Status { get; set; } = JournalEntryStatus.Draft;
    public JournalSource Source { get; set; } = JournalSource.Manual;
    public Guid? SourceId { get; set; }
    public string? SourceCode { get; set; }
    public string Code { get; set; } = string.Empty;

    /// <summary>The token the client sends back; the application regenerates it on every write.</summary>
    public Guid ConcurrencyToken { get; set; }

    /// <summary>The entry this one reverses.</summary>
    public Guid? ReversesEntryId { get; set; }

    public JournalEntry? ReversesEntry { get; set; }
    public ICollection<JournalLine> Lines { get; set; } = new List<JournalLine>();

    /// <summary>An update touches the editable fields of an entry; the identity, the code and the audit stay.</summary>
    public void MapFrom(JournalEntry source)
    {
        BusinessDate = source.BusinessDate;
        Description = source.Description;
        Status = source.Status;
    }

    /// <summary>The mirror of a posted entry: the same lines with the sides swapped.</summary>
    public static JournalEntry ReversalOf(JournalEntry original, Guid companyId) => new()
    {
        CompanyId = companyId,
        BusinessDate = original.BusinessDate,
        Description = $"Reversal of {original.Code}",
        Status = JournalEntryStatus.Posted,
        Source = original.Source,
        SourceId = original.Id,
        SourceCode = original.SourceCode,
        ReversesEntryId = original.Id,
        Lines = original.Lines.Select(line => new JournalLine
        {
            CompanyId = companyId,
            AccountId = line.AccountId,
            Debit = line.Credit,
            Credit = line.Debit,
            Description = line.Description
        }).ToList()
    };
}
