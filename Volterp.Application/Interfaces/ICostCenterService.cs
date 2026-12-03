using EitherWay;
using Volterp.Application.DTOs.CostCenterDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;

namespace Volterp.Application.Interfaces;

public interface ICostCenterService
{
    Task<PagedResult<CostCenterDto>> GetAllAsync(int pageNumber, int pageSize, Guid companyId,
        CancellationToken ct = default);

    /// <summary>The cost centre of the company: the one of another company does not exist for the caller.</summary>
    Task<Either<Error, CostCenterDto?>> GetByIdAsync(Guid id, Guid companyId, CancellationToken ct = default);

    Task<Either<Error, CostCenterDto>> CreateAsync(CreateCostCenterRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default);

    Task<Either<Error, CostCenterDto>> UpdateAsync(Guid id, UpdateCostCenterRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default);

    Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default);
}
