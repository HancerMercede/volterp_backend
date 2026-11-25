namespace Volterp.Application.DTOs.DashboardDtos;

public record DashboardResponseDto(
    DashboardDataDto Data,
    List<SalesChartDto> SalesChart,
    List<CategoryDataDto> Categories,
    List<TopProductDto> TopProducts,
    List<ActivityDto> Activities,
    List<ReminderDto> Reminders,
    DashboardStatsDto Stats
);
