using EitherWay;
using Volterp.Application.DTOs;
using Volterp.Application.DTOs.DashboardDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;

namespace Volterp.Application.Services;

public class DashboardService(IUnitOfWork unitOfWork) : IDashboardService
{
    public async Task<Either<Error, DashboardResponseDto>> GetDashboardDataAsync(
        DashboardScope scope,
        ChartWindow chartWindow,
        CancellationToken ct = default)
    {
        return await EitherAsync<Error, Unit>
            .FromRight(new Unit())
            .FlatMap(async _ => await unitOfWork.Dashboard.GetDashboardDataAsync(scope, chartWindow, ct),
                ex => new Error(ex.Message))
            .Run();
    }
}
