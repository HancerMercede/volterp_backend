using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.JournalEntryDtos;

public record CreateJournalLineRequest(
    Guid AccountId,
    decimal Debit = 0,
    decimal Credit = 0,
    string? Description = null,
    Guid? CostCenterId = null
) : IMapTo<JournalLine>
{
    public JournalLine MapTo() => new()
    {
        AccountId = AccountId,
        Debit = Debit,
        Credit = Credit,
        Description = Description,
        CostCenterId = CostCenterId
    };
}
