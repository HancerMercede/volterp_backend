using Volterp.Application.Helpers;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.Interfaces;

public interface IJournalEntryRepository
{
    Task<PagedResult<JournalEntry>> GetAllAsync(int pageNumber, int pageSize, CancellationToken ct = default);
    Task<JournalEntry?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<JournalEntry> AddEntryAsync(JournalEntry entry, CancellationToken ct = default);
    Task UpdateEntryAsync(JournalEntry entry, CancellationToken ct = default);
    Task DeleteEntryAsync(Guid id, CancellationToken ct = default);

    /// <summary>A source document produces at most one entry.</summary>
    Task<bool> ExistsSourceAsync(Guid companyId, JournalSource source, Guid? sourceId, CancellationToken ct = default);

    /// <summary>The entry a source document produced.</summary>
    Task<JournalEntry?> GetBySourceAsync(Guid companyId, JournalSource source, Guid sourceId, CancellationToken ct = default);

    /// <summary>An account with journal lines cannot be deleted.</summary>
    Task<bool> HasAccountLinesAsync(Guid companyId, Guid accountId, CancellationToken ct = default);
}
