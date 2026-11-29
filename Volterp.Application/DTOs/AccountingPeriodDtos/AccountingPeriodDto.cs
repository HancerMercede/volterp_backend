using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.AccountingPeriodDtos;

/// <summary>A period of the accounting calendar and the closing that closed it.</summary>
public record AccountingPeriodDto : IMapFrom<AccountingPeriod>
{
    public Guid Id { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public AccountingPeriodStatus Status { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public Guid? ClosedEntryId { get; set; }
    public DateTime? ReopenedAt { get; set; }
    public Guid? ReopenedBy { get; set; }
    public string? ReopenReason { get; set; }
    public DateTime CreatedAt { get; set; }

    public void MapFrom(AccountingPeriod source)
    {
        Id = source.Id;
        From = source.From;
        To = source.To;
        Status = source.Status;
        ClosedAt = source.ClosedAt;
        ClosedBy = source.ClosedBy;
        ClosedEntryId = source.ClosedEntryId;
        ReopenedAt = source.ReopenedAt;
        ReopenedBy = source.ReopenedBy;
        ReopenReason = source.ReopenReason;
        CreatedAt = source.CreatedAt;
    }
}
