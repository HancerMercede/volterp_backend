using Volterp.Application.DTOs.DgiiReportDtos;

namespace Volterp.Application.Interfaces;

public interface IDgiiReportRepository
{
    /// <summary>The fiscal documents of the sales of a period, in the order the report reads them.</summary>
    Task<IReadOnlyList<Sales607SourceDto>> GetSales607SourcesAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken ct = default);
}
