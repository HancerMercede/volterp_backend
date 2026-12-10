using EitherWay;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;

namespace Volterp.Application.Interfaces;

public interface IDgiiReportService
{
    /// <summary>The month of the format 607: the rows of the detail and the summary of the consumption.</summary>
    Task<Either<Error, Sales607MonthDto>> GetSales607RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);

    /// <summary>The file of the format 607 of a month, ready for the Office Virtual.</summary>
    Task<Either<Error, Sales607TextDto>> GetSales607TextAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);

    /// <summary>The rows of the format 608 of a month: one per annulled document.</summary>
    Task<Either<Error, IReadOnlyList<Sales608RowDto>>> GetSales608RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);

    /// <summary>The file of the format 608 of a month, ready for the Office Virtual.</summary>
    Task<Either<Error, Sales608TextDto>> GetSales608TextAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);

    /// <summary>The rows of the format 606 of a month: one per purchase of the period.</summary>
    Task<Either<Error, IReadOnlyList<Sales606RowDto>>> GetSales606RowsAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);

    /// <summary>The file of the format 606 of a month, ready for the Office Virtual.</summary>
    Task<Either<Error, Sales606TextDto>> GetSales606TextAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);

    /// <summary>
    /// The summary of a period: the taxpayer that files, the three formats
    /// with the count of records their file carries and the name of that
    /// file, and what stayed out of the file.
    /// </summary>
    Task<Either<Error, DgiiPeriodSummaryDto>> GetPeriodSummaryAsync(
        int year, int month, Guid companyId, CancellationToken ct = default);
}
