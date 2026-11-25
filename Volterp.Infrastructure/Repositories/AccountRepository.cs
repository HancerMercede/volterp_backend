using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class AccountRepository(VolterpDbContext context) :
    RepositoryBase<Account>(context),
    IAccountRepository
{
    // The tenant filter scopes the query: the chart lists every account of the company, the inactive ones included.
    public async Task<PagedResult<Account>> GetAllAsync(int pageNumber, int pageSize,
        CancellationToken ct = default)
        => await GetAllAsync(_ => true, pageNumber, pageSize, ct);

    public override async Task<Account?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await GetByCondictionsAsync(e => e.Id == id, ct);

    public async Task<Account> AddAccountAsync(Account entity, CancellationToken ct = default)
    {
        await AddAsync(entity, ct);
        return entity;
    }

    public async Task UpdateAccountAsync(Account entity, CancellationToken ct = default)
        => await UpdateAsync(entity, ct);

    public async Task DeleteAccountAsync(Guid id, CancellationToken ct = default)
    {
        var account = await GetByIdAsync(id, ct);
        if (account is not null)
            await DeleteAsync(account, ct);
    }

    public async Task<bool> ExistsCodeAsync(Guid companyId, string code, Guid? excludeId = null,
        CancellationToken ct = default)
    {
        if (excludeId.HasValue)
            return await ExistsAsync(a => a.CompanyId == companyId && a.Code == code && a.Id != excludeId.Value, ct);

        return await ExistsAsync(a => a.CompanyId == companyId && a.Code == code, ct);
    }

    public async Task<Account?> GetByCodeAsync(Guid companyId, string code, CancellationToken ct = default)
        => await GetByCondictionsAsync(a => a.CompanyId == companyId && a.Code == code, ct);

    public async Task<bool> HasChildrenAsync(Guid companyId, Guid parentId, CancellationToken ct = default)
        => await ExistsAsync(a => a.CompanyId == companyId && a.ParentId == parentId, ct);
}
