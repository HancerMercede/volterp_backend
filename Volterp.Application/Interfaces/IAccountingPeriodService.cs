using EitherWay;
using Volterp.Application.DTOs.AccountingPeriodDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;

namespace Volterp.Application.Interfaces;

public interface IAccountingPeriodService
{
    Task<PagedResult<AccountingPeriodDto>> GetAllAsync(int pageNumber, int pageSize, Guid companyId,
        CancellationToken ct = default);

    Task<Either<Error, AccountingPeriodDto?>> GetByIdAsync(Guid id, Guid companyId, CancellationToken ct = default);

    Task<Either<Error, AccountingPeriodDto>> CreateAsync(CreateAccountingPeriodRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default);

    Task<Either<Error, AccountingPeriodDto>> CloseAsync(Guid id, Guid companyId, Guid? userId,
        CancellationToken ct = default);

    Task<Either<Error, AccountingPeriodDto>> ReopenAsync(Guid id, ReopenAccountingPeriodRequest request,
        Guid companyId, Guid? userId, CancellationToken ct = default);
}
