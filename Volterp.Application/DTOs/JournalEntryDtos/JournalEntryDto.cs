using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.JournalEntryDtos;

public record JournalEntryDto : IMapFrom<JournalEntry>
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public DateOnly BusinessDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public JournalEntryStatus Status { get; set; }
    public JournalSource Source { get; set; }
    public Guid? SourceId { get; set; }
    public string? SourceCode { get; set; }
    public Guid ConcurrencyToken { get; set; }
    public Guid? ReversesEntryId { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public List<JournalLineDto> Lines { get; set; } = [];

    public void MapFrom(JournalEntry source)
    {
        Id = source.Id;
        Code = source.Code;
        BusinessDate = source.BusinessDate;
        Description = source.Description;
        Status = source.Status;
        Source = source.Source;
        SourceId = source.SourceId;
        SourceCode = source.SourceCode;
        ConcurrencyToken = source.ConcurrencyToken;
        ReversesEntryId = source.ReversesEntryId;
        CreatedAt = source.CreatedAt;
        CreatedBy = source.CreatedBy;
        Lines = source.Lines.MapTo<JournalLine, JournalLineDto>().ToList();
    }
}
