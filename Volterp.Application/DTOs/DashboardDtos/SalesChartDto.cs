namespace Volterp.Application.DTOs.DashboardDtos;

public record SalesChartDto(
    // Carries the label of the bucket: the day name for a daily bucket, the short
    // month name for a monthly one. The field keeps its name for compatibility.
    string Day,
    decimal Sales,
    decimal Purchases
);
