using EitherWay;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;

namespace Volterp.Application.Interfaces;

public interface IDgiiReportService
{
    /// <summary>The month of the format 607: the rows of the detail and the summary of the consumption.</summary>
    Task<Either<Error, Sales607MonthDto>> GetSales607RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);
}
