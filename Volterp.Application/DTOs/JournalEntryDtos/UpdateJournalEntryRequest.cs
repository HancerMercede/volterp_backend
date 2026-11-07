using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.JournalEntryDtos;

public record UpdateJournalEntryRequest(
    string Description,
    IReadOnlyList<CreateJournalLineRequest>? Lines,
    Guid ConcurrencyToken,
    DateOnly? BusinessDate = null,
    JournalEntryStatus Status = JournalEntryStatus.Draft
) : IMapTo<JournalEntry>
{
    /// <summary>An update carries the fields of a create: the projection lives in one place.</summary>
    public JournalEntry MapTo()
        => new CreateJournalEntryRequest(Description, Lines, BusinessDate, Status).MapTo();
}
