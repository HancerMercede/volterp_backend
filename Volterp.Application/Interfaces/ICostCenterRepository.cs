using Volterp.Application.Helpers;
using Volterp.Domain.Entities;

namespace Volterp.Application.Interfaces;

public interface ICostCenterRepository
{
    Task<PagedResult<CostCenter>> GetAllAsync(Guid companyId, int pageNumber, int pageSize,
        CancellationToken ct = default);
    Task<CostCenter?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CostCenter> AddCostCenterAsync(CostCenter costCenter, CancellationToken ct = default);
    Task UpdateCostCenterAsync(CostCenter costCenter, CancellationToken ct = default);
    Task DeleteCostCenterAsync(Guid id, CancellationToken ct = default);

    /// <summary>The code is unique per company: another tenant may own the same code.</summary>
    Task<bool> ExistsCodeAsync(Guid companyId, string code, Guid? excludeId = null,
        CancellationToken ct = default);

    /// <summary>A cost centre that has journal lines cannot be deleted.</summary>
    Task<bool> HasJournalLinesAsync(Guid companyId, Guid costCenterId, CancellationToken ct = default);
}
