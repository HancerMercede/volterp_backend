using Volterp.Application.DTOs;
using Volterp.Application.DTOs.DashboardDtos;
using Volterp.Domain.Enums;

namespace Volterp.Application.Interfaces;

public interface IDashboardRepository
{
    Task<DashboardResponseDto> GetDashboardDataAsync(
        DashboardScope scope,
        ChartWindow chartWindow,
        CancellationToken ct = default);
}
