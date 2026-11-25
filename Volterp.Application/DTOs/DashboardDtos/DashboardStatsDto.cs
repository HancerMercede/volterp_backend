namespace Volterp.Application.DTOs.DashboardDtos;

public record DashboardStatsDto(
    int OrdersCompleted,
    int OrdersPending,
    int NewProducts,
    int ActiveSuppliers
);
