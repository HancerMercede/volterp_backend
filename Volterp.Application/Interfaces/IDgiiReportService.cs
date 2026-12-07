using EitherWay;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;

namespace Volterp.Application.Interfaces;

public interface IDgiiReportService
{
    /// <summary>The rows of the format 607 of a month: one per fiscal document.</summary>
    Task<Either<Error, IReadOnlyList<Sales607RowDto>>> GetSales607RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);
}
