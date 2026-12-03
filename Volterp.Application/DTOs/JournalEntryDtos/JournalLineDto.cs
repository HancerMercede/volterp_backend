using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.JournalEntryDtos;

public record JournalLineDto : IMapFrom<JournalLine>
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string? Description { get; set; }
    public Guid? CostCenterId { get; set; }

    public void MapFrom(JournalLine source)
    {
        Id = source.Id;
        AccountId = source.AccountId;
        Debit = source.Debit;
        Credit = source.Credit;
        Description = source.Description;
        CostCenterId = source.CostCenterId;
    }
}
