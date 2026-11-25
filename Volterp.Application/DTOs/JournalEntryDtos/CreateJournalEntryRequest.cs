using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.JournalEntryDtos;

public record CreateJournalEntryRequest(
    string Description,
    IReadOnlyList<CreateJournalLineRequest>? Lines,
    DateOnly? BusinessDate = null,
    JournalEntryStatus Status = JournalEntryStatus.Posted,
    JournalSource Source = JournalSource.Manual,
    Guid? SourceId = null,
    string? SourceCode = null
) : IMapTo<JournalEntry>
{
    public JournalEntry MapTo()
    {
        // CompanyId is set by the service from the JWT-derived company, never from the request.
        return new JournalEntry
        {
            Description = Description?.Trim() ?? string.Empty,
            BusinessDate = BusinessDate ?? default,
            Status = Status,
            Source = Source,
            SourceId = SourceId,
            SourceCode = SourceCode,
            Lines = Lines?.Select(line => line.MapTo()).ToList() ?? []
        };
    }
}
