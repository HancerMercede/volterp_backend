using EitherWay;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Application.Exceptions.AppErrors;

namespace Volterp.Application.Interfaces;

public interface IAccountingReportService
{
    Task<Either<Error, BalanceDto>> GetBalanceAsync(DateOnly? from, DateOnly? to, Guid companyId,
        CancellationToken ct = default);

    Task<Either<Error, IncomeStatementDto>> GetIncomeStatementAsync(DateOnly? from, DateOnly? to, Guid companyId,
        CancellationToken ct = default);
}
