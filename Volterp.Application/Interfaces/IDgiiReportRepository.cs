using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Application.Interfaces;

public interface IDgiiReportRepository
{
    /// <summary>The fiscal documents of the sales of a period, in the order the report reads them.</summary>
    Task<IReadOnlyList<Sales607SourceDto>> GetSales607SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>The documents annulled during a period, whatever month they were issued in.</summary>
    Task<IReadOnlyList<Sales608SourceDto>> GetSales608SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default);

    /// <summary>The purchases of a period, with their lines, in the order the report reads them.</summary>
    Task<IReadOnlyList<Sales606SourceDto>> GetSales606SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default);
}
