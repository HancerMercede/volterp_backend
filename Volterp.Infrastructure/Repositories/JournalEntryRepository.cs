using Microsoft.EntityFrameworkCore;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class JournalEntryRepository(VolterpDbContext context) :
    RepositoryBase<JournalEntry>(context),
    IJournalEntryRepository
{
    // The tenant filter scopes the query: the journal lists every entry of the company.
    public async Task<PagedResult<JournalEntry>> GetAllAsync(int pageNumber, int pageSize,
        CancellationToken ct = default)
        => await GetAllAsync(_ => true, pageNumber, pageSize, ct, query => query.Include(e => e.Lines));

    /// <summary>The entry arrives tracked: the change tracker knows which lines went and which arrived.</summary>
    public override async Task<JournalEntry?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await context.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<JournalEntry> AddEntryAsync(JournalEntry entity, CancellationToken ct = default)
    {
        await AddAsync(entity, ct);
        return entity;
    }

    public Task UpdateEntryAsync(JournalEntry entity, CancellationToken ct = default)
    {
        context.Entry(entity).State = EntityState.Modified;
        return Task.CompletedTask;
    }

    public async Task DeleteEntryAsync(Guid id, CancellationToken ct = default)
    {
        var entry = await GetByIdAsync(id, ct);
        if (entry is not null)
            await DeleteAsync(entry, ct);
    }

    public async Task<bool> ExistsSourceAsync(Guid companyId, JournalSource source, Guid? sourceId,
        CancellationToken ct = default)
        => await ExistsAsync(e => e.CompanyId == companyId && e.Source == source && e.SourceId == sourceId, ct);

    public async Task<JournalEntry?> GetBySourceAsync(Guid companyId, JournalSource source, Guid sourceId,
        CancellationToken ct = default)
        => await context.JournalEntries
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.CompanyId == companyId && e.Source == source && e.SourceId == sourceId, ct);

    public async Task<bool> HasAccountLinesAsync(Guid companyId, Guid accountId, CancellationToken ct = default)
        => await context.JournalLines.AnyAsync(l => l.CompanyId == companyId && l.AccountId == accountId, ct);
}
