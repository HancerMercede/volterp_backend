using Microsoft.EntityFrameworkCore;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;

namespace Volterp.Infrastructure.Repositories;

public class CostCenterRepository(VolterpDbContext context) :
    RepositoryBase<CostCenter>(context),
    ICostCenterRepository
{
    public async Task<PagedResult<CostCenter>> GetAllAsync(Guid companyId, int pageNumber, int pageSize,
        CancellationToken ct = default)
        => await GetAllAsync(c => c.CompanyId == companyId, pageNumber, pageSize, ct);

    public override async Task<CostCenter?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await GetByCondictionsAsync(c => c.Id == id, ct);

    public async Task<CostCenter> AddCostCenterAsync(CostCenter costCenter, CancellationToken ct = default)
    {
        await AddAsync(costCenter, ct);
        return costCenter;
    }

    public async Task UpdateCostCenterAsync(CostCenter costCenter, CancellationToken ct = default)
        => await UpdateAsync(costCenter, ct);

    public async Task DeleteCostCenterAsync(Guid id, CancellationToken ct = default)
    {
        var costCenter = await GetByIdAsync(id, ct);
        if (costCenter is not null)
            await DeleteAsync(costCenter, ct);
    }

    public async Task<bool> ExistsCodeAsync(Guid companyId, string code, Guid? excludeId = null,
        CancellationToken ct = default)
    {
        if (excludeId.HasValue)
            return await ExistsAsync(c => c.CompanyId == companyId && c.Code == code && c.Id != excludeId.Value, ct);

        return await ExistsAsync(c => c.CompanyId == companyId && c.Code == code, ct);
    }

    /// <summary>The lines that name the cost centre are the ones that keep it alive.</summary>
    public async Task<bool> HasJournalLinesAsync(Guid companyId, Guid costCenterId, CancellationToken ct = default)
        => await context.JournalLines
            .AnyAsync(line => line.CompanyId == companyId && line.CostCenterId == costCenterId, ct);
}
